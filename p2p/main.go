package main

import (
	"bufio"
	"bytes"
	"compress/zlib"
	"context"
	"crypto/aes"
	"crypto/cipher"
	"crypto/rand"
	"crypto/sha256"
	"encoding/base64"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"os"
	"strings"
	"time"

	"github.com/coder/websocket"
	"github.com/pion/webrtc/v4"
)

var encoding = base64.RawURLEncoding

type signal struct {
	ID  string
	SDP webrtc.SessionDescription
}
type room struct {
	cipher.AEAD
	path string
}

func newRoom(code string) (room, error) {
	key, err := encoding.DecodeString(code)
	if err != nil || len(key) != 16 || encoding.EncodeToString(key) != code {
		return room{}, errors.New("invalid room")
	}
	block, err := aes.NewCipher(key)
	if err != nil {
		return room{}, err
	}
	box, err := cipher.NewGCMWithRandomNonce(block)
	id := sha256.Sum256(key)
	return room{box, "/v1/p2p/" + hex.EncodeToString(id[:])}, err
}
func (r room) seal(m signal) string {
	data, _ := json.Marshal(m)
	// Keep manual replies small enough to fit in a chat message.
	var buf bytes.Buffer
	w := zlib.NewWriter(&buf)
	w.Write(data)
	w.Close()
	return encoding.EncodeToString(r.Seal(nil, nil, buf.Bytes(), nil))
}
func (r room) unpack(raw string) (m signal, ok bool) {
	if len(raw) > 32768 {
		return
	}
	data, err := encoding.DecodeString(raw)
	if err != nil {
		return
	}
	data, err = r.Open(nil, nil, data, nil)
	if err != nil {
		return
	}
	reader, err := zlib.NewReader(bytes.NewReader(data))
	if err != nil {
		return
	}
	defer reader.Close()
	data, err = io.ReadAll(io.LimitReader(reader, 65537))
	if err != nil || len(data) > 65536 {
		return
	}
	ok = json.Unmarshal(data, &m) == nil && len(m.ID) == 32
	return
}

func describe(ctx context.Context, pc *webrtc.PeerConnection, offer bool) (webrtc.SessionDescription, error) {
	var s webrtc.SessionDescription
	var err error
	if offer {
		s, err = pc.CreateOffer(nil)
	} else {
		s, err = pc.CreateAnswer(nil)
	}
	if err != nil {
		return s, err
	}
	done := webrtc.GatheringCompletePromise(pc)
	if err = pc.SetLocalDescription(s); err != nil {
		return s, err
	}
	select {
	case <-done:
		return *pc.LocalDescription(), nil
	case <-ctx.Done():
		return s, ctx.Err()
	case <-time.After(14 * time.Second):
		return s, errors.New("gather timeout")
	}
}

// The room key and TURN credentials never go to the rendezvous service.
// Offer/answer text can also be exchanged via the launcher's clipboard.
func rendezvous(ctx context.Context, url string, in chan<- string, out <-chan string) {
	dial, stop := context.WithTimeout(ctx, 6*time.Second)
	c, _, err := websocket.Dial(dial, url, nil)
	stop()
	if err != nil {
		fmt.Println("manual")
		return
	}
	defer c.CloseNow()
	c.SetReadLimit(32768)
	fmt.Println("ready")
	closed := make(chan struct{})
	go func() {
		defer close(closed)
		for {
			_, data, err := c.Read(ctx)
			if err != nil {
				return
			}
			select {
			case in <- string(data):
			case <-ctx.Done():
				return
			}
		}
	}()
	defer fmt.Println("manual")
	for {
		select {
		case <-ctx.Done():
			return
		case <-closed:
			return
		case msg := <-out:
			w, cancel := context.WithTimeout(ctx, 6*time.Second)
			err := c.Write(w, websocket.MessageText, []byte(msg))
			cancel()
			if err != nil {
				return
			}
		}
	}
}

func main() {
	if len(os.Args) != 3 || (os.Args[1] != "host" && os.Args[1] != "guest") {
		return
	}
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	scanner := bufio.NewScanner(os.Stdin)
	if !scanner.Scan() {
		return
	}
	r, err := newRoom(scanner.Text())
	if err != nil {
		fmt.Println("invalid")
		return
	}
	incoming := make(chan string, 8)
	outgoing := make(chan string, 8)
	go func() {
		for scanner.Scan() {
			select {
			case incoming <- scanner.Text():
			case <-ctx.Done():
				return
			}
		}
		cancel()
	}()
	host := os.Args[1] == "host"
	b := bridge{host: host, game: "127.0.0.1:27460", announce: func(s string) { fmt.Println(s) }}
	if os.Args[2] == "voice" {
		b.voice = "127.0.0.1:64738"
	}
	b.config.ICEServers = []webrtc.ICEServer{{URLs: []string{"stun:stun.l.google.com:19302"}}}
	if turn := os.Getenv("RDR2COOP_TURN_URL"); strings.HasPrefix(turn, "turn:") || strings.HasPrefix(turn, "turns:") {
		b.config.ICEServers = append(b.config.ICEServers, webrtc.ICEServer{URLs: []string{turn}, Username: os.Getenv("RDR2COOP_TURN_USER"), Credential: os.Getenv("RDR2COOP_TURN_PASSWORD")})
	}
	base := os.Getenv("RDR2COOP_SIGNAL_URL")
	if base == "" {
		base = "wss://rdr2coop-rooms.beese.workers.dev"
	}
	if strings.HasPrefix(base, "wss://") {
		go rendezvous(ctx, strings.TrimSuffix(base, "/")+r.path+"?role="+os.Args[1], incoming, outgoing)
	} else {
		fmt.Println("manual")
	}
	send := func(s signal) {
		msg := r.seal(s)
		fmt.Println("signal " + msg)
		select {
		case outgoing <- msg:
		default:
		}
	}
	peers := make(map[string]*webrtc.PeerConnection)
	connect := func(id string, remote *webrtc.SessionDescription) error {
		pc, err := b.peer(ctx)
		if err != nil {
			return err
		}
		if remote != nil {
			err = pc.SetRemoteDescription(*remote)
		}
		if err != nil {
			pc.Close()
			return err
		}
		s, err := describe(ctx, pc, !host)
		if err != nil {
			pc.Close()
			return err
		}
		peers[id] = pc
		send(signal{id, s})
		time.AfterFunc(120*time.Second, func() {
			if pc.ConnectionState() != webrtc.PeerConnectionStateConnected && pc.ConnectionState() != webrtc.PeerConnectionStateClosed {
				pc.Close()
				fmt.Println("timeout")
			}
		})
		return nil
	}
	if !host {
		var id [16]byte
		rand.Read(id[:])
		if connect(hex.EncodeToString(id[:]), nil) != nil {
			fmt.Println("failed")
			return
		}
	}
	for {
		select {
		case <-ctx.Done():
			return
		case raw := <-incoming:
			m, ok := r.unpack(raw)
			if !ok {
				fmt.Println("invalid")
				continue
			}
			for id, pc := range peers {
				if pc.ConnectionState() == webrtc.PeerConnectionStateClosed {
					delete(peers, id)
				}
			}
			if host && m.SDP.Type == webrtc.SDPTypeOffer {
				if pc := peers[m.ID]; pc != nil {
					send(signal{m.ID, *pc.LocalDescription()})
					continue
				}
				if len(peers) >= 3 {
					fmt.Println("full")
					continue
				}
				if connect(m.ID, &m.SDP) != nil {
					fmt.Println("failed")
				}
			} else if !host && m.SDP.Type == webrtc.SDPTypeAnswer {
				if pc := peers[m.ID]; pc != nil && pc.RemoteDescription() == nil {
					if pc.SetRemoteDescription(m.SDP) != nil {
						fmt.Println("failed")
					}
				}
			}
		}
	}
}
