package main

import (
	"context"
	"github.com/pion/webrtc/v4"
	"io"
	"net"
	"testing"
	"time"
)

func TestSignaling(t *testing.T) {
	r, err := newRoom("AAECAwQFBgcICQoLDA0ODw")
	if err != nil {
		t.Fatal(err)
	}
	other, _ := newRoom("AQECAwQFBgcICQoLDA0ODw")
	s := signal{"12345678901234567890123456789012", webrtc.SessionDescription{Type: webrtc.SDPTypeOffer, SDP: "test"}}
	m := r.seal(s)
	if _, ok := other.unpack(m); ok {
		t.Fatal("wrong invite")
	}
	if v, ok := r.unpack(m); !ok || v.SDP.SDP != "test" {
		t.Fatal("signal roundtrip")
	}
	if _, err := newRoom("abc"); err == nil {
		t.Fatal("bad invite")
	}
}

func TestWebRTC(t *testing.T) {
	ctx, cancel := context.WithTimeout(context.Background(), 20*time.Second)
	defer cancel()
	udp := func() *net.UDPConn {
		u, err := net.ListenUDP("udp4", &net.UDPAddr{IP: net.IPv4(127, 0, 0, 1)})
		if err != nil {
			t.Fatal(err)
		}
		u.SetDeadline(time.Now().Add(18 * time.Second))
		t.Cleanup(func() { u.Close() })
		return u
	}
	tcp := func() net.Listener {
		l, e := net.Listen("tcp4", "127.0.0.1:0")
		if e != nil {
			t.Fatal(e)
		}
		t.Cleanup(func() { l.Close() })
		return l
	}
	relay, game, probe, port := udp(), udp(), udp(), udp()
	voice, proxy := tcp(), tcp()
	events := make(chan string, 20)
	host := bridge{host: true, game: relay.LocalAddr().String(), voice: voice.Addr().String(), announce: func(s string) { events <- s }}
	guest := bridge{game: port.LocalAddr().String(), voice: proxy.Addr().String(), announce: host.announce}
	port.Close()
	proxy.Close()
	a, e := host.peer(ctx)
	if e != nil {
		t.Fatal(e)
	}
	defer a.Close()
	b, e := guest.peer(ctx)
	if e != nil {
		t.Fatal(e)
	}
	defer b.Close()
	offer, e := describe(ctx, b, true)
	if e != nil {
		t.Fatal(e)
	}
	if e = a.SetRemoteDescription(offer); e != nil {
		t.Fatal(e)
	}
	answer, e := describe(ctx, a, false)
	if e != nil {
		t.Fatal(e)
	}
	if e = b.SetRemoteDescription(answer); e != nil {
		t.Fatal(e)
	}
	for range 2 {
		select {
		case s := <-events:
			if s != "direct" {
				t.Fatal(s)
			}
		case <-ctx.Done():
			t.Fatal("ICE timeout")
		}
	}
	read := func(u *net.UDPConn, want string) *net.UDPAddr {
		buf := make([]byte, 65536)
		n, from, e := u.ReadFromUDP(buf)
		if e != nil || string(buf[:n]) != want {
			t.Fatal(want, e)
		}
		return from
	}
	game.WriteToUDP([]byte("player"), port.LocalAddr().(*net.UDPAddr))
	dst := read(relay, "player")
	probe.WriteToUDP([]byte("RDCQ"), port.LocalAddr().(*net.UDPAddr))
	read(relay, "RDCQ")
	relay.WriteToUDP([]byte("RDCA"), dst)
	read(probe, "RDCA")
	relay.WriteToUDP([]byte("world"), dst)
	read(game, "world")
	for range 2 {
		go func() {
			c, e := voice.Accept()
			if e == nil {
				defer c.Close()
				io.Copy(c, c)
			}
		}()
		c, e := net.DialTimeout("tcp4", guest.voice, 2*time.Second)
		if e != nil {
			t.Fatal(e)
		}
		c.SetDeadline(time.Now().Add(4 * time.Second))
		c.Write([]byte("mumble"))
		buf := make([]byte, 6)
		if _, e = io.ReadFull(c, buf); e != nil || string(buf) != "mumble" {
			t.Fatalf("voice %v", e)
		}
		c.Close()
	}
}
