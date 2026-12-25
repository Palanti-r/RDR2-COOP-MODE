// The bridge is a private child of the launcher. Each guest gets its own
// loopback source port at the host relay, preserving protocol 14 unchanged.
package main

import (
	"context"
	"errors"
	"io"
	"net"
	"strconv"
	"sync"
	"sync/atomic"
	"time"

	"github.com/pion/webrtc/v4"
)

type bridge struct {
	host        bool
	autoAdmit   bool
	slot        string
	game, voice string
	config      webrtc.Configuration
	announce    func(string)
}

func (b bridge) peer(ctx context.Context) (*webrtc.PeerConnection, error) {
	var settings webrtc.SettingEngine
	settings.DetachDataChannels()
	settings.SetNetworkTypes([]webrtc.NetworkType{webrtc.NetworkTypeUDP4})
	settings.SetICETimeouts(8*time.Second, 20*time.Second, 2*time.Second)
	pc, err := webrtc.NewAPI(webrtc.WithSettingEngine(settings)).NewPeerConnection(b.config)
	if err != nil {
		return nil, err
	}
	life, cancel := context.WithCancel(ctx)
	go func() { <-life.Done(); _ = pc.Close() }()
	pc.OnConnectionStateChange(func(s webrtc.PeerConnectionState) {
		if s == webrtc.PeerConnectionStateFailed || s == webrtc.PeerConnectionStateClosed {
			cancel()
		}
	})
	var gameOnce sync.Once
	var gameChannel atomic.Bool
	var calls atomic.Int32
	game := func(dc *webrtc.DataChannel) {
		dc.OnOpen(func() {
			gameOnce.Do(func() {
				stream, err := dc.Detach()
				if err != nil {
					cancel()
					return
				}
				go func() {
					defer cancel()
					defer stream.Close()
					if err := b.play(life, pc, stream); err != nil && life.Err() == nil {
						b.announce("game-error")
					}
				}()
			})
		})
	}
	if b.host {
		pc.OnDataChannel(func(dc *webrtc.DataChannel) {
			switch dc.Label() {
			case "game":
				if !gameChannel.CompareAndSwap(false, true) {
					_ = dc.Close()
					return
				}
				game(dc)
			case "voice":
				dc.OnOpen(func() {
					stream, err := dc.Detach()
					if err != nil {
						return
					}
					defer stream.Close()
					if b.voice == "" {
						return
					}
					defer calls.Add(-1)
					if calls.Add(1) > 2 {
						return
					}
					c, err := net.DialTimeout("tcp4", b.voice, 3*time.Second)
					if err == nil {
						pipe(life, c, stream)
					}
				})
			default:
				_ = dc.Close()
			}
		})
	} else {
		ordered, retries := false, uint16(0)
		dc, err := pc.CreateDataChannel("game", &webrtc.DataChannelInit{Ordered: &ordered, MaxRetransmits: &retries})
		if err != nil {
			cancel()
			return nil, err
		}
		game(dc)
	}
	return pc, nil
}

func (b bridge) play(ctx context.Context, pc *webrtc.PeerConnection, stream io.ReadWriteCloser) error {
	addr, err := net.ResolveUDPAddr("udp4", b.game)
	if err != nil || !addr.IP.IsLoopback() {
		return errors.New("invalid loopback endpoint")
	}
	var u *net.UDPConn
	if b.host {
		u, err = net.DialUDP("udp4", nil, addr)
	} else {
		u, err = net.ListenUDP("udp4", addr)
	}
	if err != nil {
		return err
	}
	defer u.Close()
	if b.host && b.slot != "" {
		b.announce("bridge " + b.slot + " " + strconv.Itoa(u.LocalAddr().(*net.UDPAddr).Port))
	}
	stop := context.AfterFunc(ctx, func() { u.Close(); stream.Close() })
	defer stop()
	if !b.host && b.voice != "" {
		l, err := net.Listen("tcp4", b.voice)
		if err != nil {
			b.announce("voice-error")
		} else {
			defer l.Close()
			go acceptVoice(ctx, pc, l)
		}
	}
	route := "connected"
	if pair, err := pc.SCTP().Transport().ICETransport().GetSelectedCandidatePair(); err == nil && pair != nil {
		route = "direct"
		if pair.Local.Typ == webrtc.ICECandidateTypeRelay || pair.Remote.Typ == webrtc.ICECandidateTypeRelay {
			route = "relayed"
		}
	}
	b.announce(route)
	defer b.announce("disconnected")
	// A launcher discovery query must not redirect an active game's replies.
	var client, probe atomic.Pointer[net.UDPAddr]
	go func() {
		defer u.Close()
		buf := make([]byte, 65536)
		for {
			n, err := stream.Read(buf)
			if err != nil || n <= 0 || n > 65507 {
				return
			}
			if b.host {
				_, err = u.Write(buf[:n])
			} else {
				dst := client.Load()
				if n >= 4 && string(buf[:4]) == "RDCA" {
					dst = probe.Load()
				}
				if dst == nil {
					continue
				}
				_, err = u.WriteToUDP(buf[:n], dst)
			}
			if err != nil {
				return
			}
		}
	}()
	buf := make([]byte, 65536)
	for {
		n, src, err := u.ReadFromUDP(buf)
		if err != nil {
			return nil
		}
		if n == 0 {
			continue
		}
		if !b.host {
			if n >= 4 && string(buf[:4]) == "RDCQ" {
				probe.Store(src)
			} else {
				client.Store(src)
			}
		}
		if _, err = stream.Write(buf[:n]); err != nil {
			return err
		}
	}
}

func acceptVoice(ctx context.Context, pc *webrtc.PeerConnection, l net.Listener) {
	for {
		c, err := l.Accept()
		if err != nil {
			return
		}
		dc, err := pc.CreateDataChannel("voice", nil)
		if err != nil {
			c.Close()
			continue
		}
		timer := time.AfterFunc(10*time.Second, func() { c.Close(); dc.Close() })
		dc.OnOpen(func() {
			timer.Stop()
			s, err := dc.Detach()
			if err != nil {
				c.Close()
				return
			}
			pipe(ctx, c, s)
		})
	}
}

// Mumble's TLS stream stays intact on an ordered, reliable data channel.
func pipe(ctx context.Context, c net.Conn, s io.ReadWriteCloser) {
	closeBoth := func() { c.Close(); s.Close() }
	stop := context.AfterFunc(ctx, closeBoth)
	defer stop()
	defer closeBoth()
	go func() {
		defer closeBoth()
		_, _ = io.CopyBuffer(struct{ io.Writer }{s}, struct{ io.Reader }{c}, make([]byte, 8192))
	}()
	_, _ = io.CopyBuffer(struct{ io.Writer }{c}, s, make([]byte, 65536))
}
