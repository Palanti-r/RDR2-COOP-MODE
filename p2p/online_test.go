package main

import (
	"context"
	"net/http"
	"net/http/httptest"
	"net/url"
	"strings"
	"testing"

	"github.com/coder/websocket"
)

func TestOnlineUpgrade(t *testing.T) {
	t.Setenv("RDR2COOP_TURN_URL", "")
	token := strings.Repeat("A", 22)
	r, _ := newRoom(token)
	h, err := listing(token + " 1 VGVzdA")
	if err != nil {
		t.Fatal(err)
	}
	srv := httptest.NewTLSServer(http.HandlerFunc(func(w http.ResponseWriter, req *http.Request) {
		if req.Header.Get("X-Coop-Code") != token || req.Header.Get("X-Coop-Locked") != "1" || req.URL.Path != r.path {
			t.Error("wrong listing")
		}
		w.Header().Set("X-Coop-Online", "1")
		w.Header().Set("X-Coop-Turn-User", "user")
		w.Header().Set("X-Coop-Turn-Password", "pass")
		c, err := websocket.Accept(w, req, nil)
		if err != nil {
			t.Error(err)
			return
		}
		c.CloseNow()
	}))
	defer srv.Close()
	prev := httpClient
	httpClient = srv.Client()
	defer func() { httpClient = prev }()
	u, _ := url.Parse("wss" + strings.TrimPrefix(srv.URL, "https"))
	b := bridge{}
	c := openRoom(context.Background(), u, r, "host", h, &b)
	if c == nil {
		t.Fatal("upgrade failed")
	}
	c.CloseNow()
	if len(b.config.ICEServers) != 1 || b.config.ICEServers[0].Username != "user" || len(b.config.ICEServers[0].URLs) != 2 {
		t.Fatal("TURN not configured")
	}
}

func TestPrivateListing(t *testing.T) {
	h, err := listing("-")
	if err != nil || len(h) != 0 {
		t.Fatal("private listing")
	}
	if _, err := listing("bad 1 VGVzdA"); err == nil {
		t.Fatal("invalid invite")
	}
	t.Setenv("RDR2COOP_SIGNAL_URL", "ws://localhost")
	if origin() != nil {
		t.Fatal("insecure origin")
	}
}
