package main

import (
	"context"
	"encoding/hex"
	"fmt"
	"os"
	"strconv"
	"strings"
	"time"

	"github.com/pion/webrtc/v4"
)

func relayOnly(config *webrtc.Configuration) bool {
	var relays []webrtc.ICEServer
	for _, server := range config.ICEServers {
		pass, _ := server.Credential.(string)
		if server.Username == "" || pass == "" {
			continue
		}
		for _, raw := range server.URLs {
			if strings.HasPrefix(raw, "turn:") || strings.HasPrefix(raw, "turns:") {
				server.URLs = []string{raw}
				relays = append(relays, server)
			}
		}
	}
	config.ICETransportPolicy = webrtc.ICETransportPolicyRelay
	config.ICEServers = relays
	return len(relays) != 0
}

type request struct {
	offer signal
	until time.Time
}

// A seat comes from the listener. The short tag is only a comparison
// aid for the players, never an identity or an authorization credential.
func (b *bridge) moderate(ctx context.Context, r room, incoming <-chan string, outgoing chan<- string,
	commands <-chan string, peers map[string]*webrtc.PeerConnection,
	connect func(string, string, *webrtc.SessionDescription) error) {
	pending := make(map[string]request)
	tick := time.NewTicker(time.Second)
	defer tick.Stop()
	remove := func(slot, action string) {
		delete(pending, slot)
		if pc := peers[slot]; pc != nil {
			delete(peers, slot)
			pc.Close()
		}
		if action != "" {
			select {
			case outgoing <- slot + ":!" + action:
			case <-ctx.Done():
			}
		}
		fmt.Println("removed", slot)
	}
	for {
		select {
		case <-ctx.Done():
			return
		case now := <-tick.C:
			for slot, req := range pending {
				if !now.Before(req.until) {
					remove(slot, "drop")
				}
			}
			for slot, pc := range peers {
				if pc.ConnectionState() == webrtc.PeerConnectionStateClosed {
					remove(slot, "drop")
				}
			}
		case cmd := <-commands:
			action, slot, ok := strings.Cut(cmd, " ")
			req, waiting := pending[slot]
			if !ok || (!waiting && peers[slot] == nil) {
				continue
			}
			switch action {
			case "allow":
				if !waiting || !time.Now().Before(req.until) {
					continue
				}
				delete(pending, slot)
				if connect(slot, req.offer.ID, &req.offer.SDP) != nil {
					remove(slot, "drop")
					fmt.Println("failed")
				} else {
					fmt.Println("approved", slot)
				}
			case "drop", "block":
				remove(slot, action)
			}
		case raw := <-incoming:
			if strings.HasPrefix(raw, "!turn ") {
				fields := strings.Fields(raw)
				if len(fields) == 3 && os.Getenv("RDR2COOP_TURN_URL") == "" {
					for i, server := range b.config.ICEServers {
						if server.Username != "" {
							b.config.ICEServers[i].Username = fields[1]
							b.config.ICEServers[i].Credential = fields[2]
						}
					}
				}
				continue
			}
			slot, body, ok := strings.Cut(raw, ":")
			n, err := strconv.ParseUint(slot, 10, 64)
			if !ok || err != nil || n == 0 || strconv.FormatUint(n, 10) != slot {
				continue
			}
			if body == "!left" {
				remove(slot, "")
				continue
			}
			if _, waiting := pending[slot]; waiting || peers[slot] != nil {
				continue
			}
			m, valid := r.unpack(body)
			if _, err := hex.DecodeString(m.ID); !valid || err != nil ||
				m.SDP.Type != webrtc.SDPTypeOffer || len(pending)+len(peers) >= 3 {
				remove(slot, "drop")
				continue
			}
			if b.autoAdmit {
				fmt.Println("admitted", slot, m.ID[:8])
				if connect(slot, m.ID, &m.SDP) != nil {
					remove(slot, "drop")
					fmt.Println("failed")
				}
				continue
			}
			pending[slot] = request{m, time.Now().Add(time.Minute)}
			fmt.Println("pending", slot, m.ID[:8])
		}
	}
}
