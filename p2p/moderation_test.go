package main

import (
	"context"
	"errors"
	"strings"
	"testing"
	"time"

	"github.com/pion/webrtc/v4"
)

func TestRelayOnly(t *testing.T) {
	cfg := webrtc.Configuration{ICEServers: []webrtc.ICEServer{{URLs: []string{"stun:example.org"}}}}
	if relayOnly(&cfg) || len(cfg.ICEServers) != 0 || cfg.ICETransportPolicy != webrtc.ICETransportPolicyRelay {
		t.Fatal("expected closed policy without TURN")
	}
	cfg.ICEServers = []webrtc.ICEServer{{URLs: []string{"stun:example.org", "turn:example.org"}, Username: "u", Credential: "p"}}
	if !relayOnly(&cfg) || len(cfg.ICEServers) != 1 || cfg.ICEServers[0].URLs[0] != "turn:example.org" {
		t.Fatal("expected TURN only")
	}
}

func TestModeration(t *testing.T) {
	ctx, cancel := context.WithTimeout(context.Background(), 3*time.Second)
	defer cancel()
	r, _ := newRoom("AAECAwQFBgcICQoLDA0ODw")
	raw := r.seal(signal{strings.Repeat("a", 32), webrtc.SessionDescription{Type: webrtc.SDPTypeOffer, SDP: "test"}})
	in, out, commands := make(chan string), make(chan string, 3), make(chan string)
	calls := make(chan string, 3)
	var b bridge
	go b.moderate(ctx, r, in, out, commands, make(map[string]*webrtc.PeerConnection),
		func(slot, id string, remote *webrtc.SessionDescription) error {
			calls <- slot
			return errors.New("stop before networking")
		})
	send := func(ch chan string, s string) {
		select {
		case ch <- s:
		case <-ctx.Done():
			t.Fatal("helper timed out")
		}
	}
	send(in, "1:"+raw)
	send(commands, "allow 2")
	send(commands, "block 1")
	select {
	case msg := <-out:
		if msg != "1:!block" || len(calls) != 0 {
			t.Fatal("unexpected admission", msg)
		}
	case <-ctx.Done():
		t.Fatal("missing block")
	}
	send(in, "2:"+raw)
	send(commands, "allow 2")
	select {
	case slot := <-calls:
		if slot != "2" {
			t.Fatal(slot)
		}
	case <-ctx.Done():
		t.Fatal("missing admission")
	}
}
