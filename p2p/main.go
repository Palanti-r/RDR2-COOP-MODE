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
	// Keep encrypted offers within the signaling frame limit.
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

func rendezvous(ctx context.Context, c *websocket.Conn, in chan<- string, out <-chan string) {
	defer c.CloseNow()
	c.SetReadLimit(32800)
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
	defer fmt.Println("offline")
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
	u := origin()
	if u == nil {
		fmt.Println("offline")
		return
	}
	if len(os.Args) == 2 && os.Args[1] == "list" {
		if browse(context.Background(), u) != nil {
			fmt.Println("offline")
		}
		return
	}
	moderated := len(os.Args) == 4 && os.Args[1] == "host" && (os.Args[3] == "approve" || os.Args[3] == "manage")
	if (!moderated && len(os.Args) != 3) || (os.Args[1] != "host" && os.Args[1] != "guest") {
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
	if !scanner.Scan() {
		return
	}
	headers, err := listing(scanner.Text())
	if err != nil {
		fmt.Println("invalid")
		return
	}
	commands := make(chan string, 8)
	if moderated {
		if os.Args[3] == "manage" && headers.Get("X-Coop-Code") != "" {
			fmt.Println("invalid")
			return
		}
		headers.Set("X-Coop-Routes", "1")
	}
	go func() {
		for scanner.Scan() {
			if moderated {
				select {
				case commands <- scanner.Text():
				case <-ctx.Done():
					return
				}
			}
		}
		cancel()
	}()
	host := os.Args[1] == "host"
	b := bridge{host: host, autoAdmit: moderated && os.Args[3] == "manage", game: "127.0.0.1:27460", announce: func(s string) { fmt.Println(s) }}
	if os.Args[2] == "voice" {
		b.voice = "127.0.0.1:64738"
	}
	b.config.ICEServers = []webrtc.ICEServer{{URLs: []string{"stun:stun.l.google.com:19302"}}}
	if turn := os.Getenv("RDR2COOP_TURN_URL"); strings.HasPrefix(turn, "turn:") || strings.HasPrefix(turn, "turns:") {
		b.config.ICEServers = append(b.config.ICEServers, webrtc.ICEServer{URLs: []string{turn}, Username: os.Getenv("RDR2COOP_TURN_USER"), Credential: os.Getenv("RDR2COOP_TURN_PASSWORD")})
	}
	c := openRoom(ctx, u, r, os.Args[1], headers, &b)
	if c == nil {
		return
	}
	if os.Getenv("RDR2COOP_RELAY_ONLY") == "1" {
		if !relayOnly(&b.config) {
			c.CloseNow()
			fmt.Println("no-relay")
			return
		}
		fmt.Println("relay-only")
	}
	signalingDone := make(chan struct{})
	go func() {
		defer close(signalingDone)
		defer cancel()
		rendezvous(ctx, c, incoming, outgoing)
	}()
	send := func(slot string, s signal) {
		msg := r.seal(s)
		if moderated {
			msg = slot + ":" + msg
		}

		select {
		case outgoing <- msg:
		case <-ctx.Done():
		}
	}
	peers := make(map[string]*webrtc.PeerConnection)
	// Closing launcher stdin or losing signaling ends the entire room.
	// Let the listener release the listing before the helper exits.
	defer func() {
		cancel()
		<-signalingDone
		for _, pc := range peers {
			_ = pc.Close()
		}
	}()
	connect := func(slot, id string, remote *webrtc.SessionDescription) error {
		session := b
		if moderated {
			session.slot = slot
		}
		pc, err := session.peer(ctx)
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
		peers[slot] = pc
		send(slot, signal{id, s})
		time.AfterFunc(120*time.Second, func() {
			if pc.ConnectionState() != webrtc.PeerConnectionStateConnected && pc.ConnectionState() != webrtc.PeerConnectionStateClosed {
				pc.Close()
				fmt.Println("timeout")
			}
		})
		return nil
	}
	if moderated {
		b.moderate(ctx, r, incoming, outgoing, commands, peers, connect)
		return
	}
	if !host {
		var id [16]byte
		rand.Read(id[:])
		key := hex.EncodeToString(id[:])
		fmt.Println("request", key[:8])
		if connect(key, key, nil) != nil {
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
					send(m.ID, signal{m.ID, *pc.LocalDescription()})
					continue
				}
				if len(peers) >= 3 {
					fmt.Println("full")
					continue
				}
				if connect(m.ID, m.ID, &m.SDP) != nil {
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
