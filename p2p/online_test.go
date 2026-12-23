package main

import (
	"context"
	"io"
	"net/http"
	"net/http/httptest"
	"net/url"
	"strings"
	"testing"

	"github.com/coder/websocket"
)

type directoryTransport func(*http.Request) (*http.Response, error)

func (f directoryTransport) RoundTrip(req *http.Request) (*http.Response, error) {
	return f(req)
}

func TestReserveDirectory(t *testing.T) {
	prev := httpClient
	defer func() { httpClient = prev }()
	for _, tc := range []struct {
		name, origin       string
		udp, peer, reserve int
		want               string
	}{
		{"empty", "", 200, 200, 0, ""},
		{"peer only down", "", 200, 503, 0, "unavailable p2p"},
		{"denied", "", 403, 200, 0, "unavailable udp"},
		{"custom", "wss://example.test", 503, 200, 0, "unavailable udp"},
		{"offline", "", 503, 503, 200, "reserve udp\nunavailable p2p\nudp 8.8.8.8"},
		{"reserve down", "", 503, 200, 503, "unavailable udp"},
	} {
		t.Run(tc.name, func(t *testing.T) {
			t.Setenv("RDR2COOP_SIGNAL_URL", tc.origin)
			u := origin()
			calls := 0
			httpClient = &http.Client{Transport: directoryTransport(func(req *http.Request) (*http.Response, error) {
				status, body := tc.udp, `{"rooms":[]}`
				switch req.URL.String() {
				case "https://" + u.Host + "/v1/online":
					status, body = tc.peer, "[]"
				case "https://" + u.Host + "/v1/rooms":
				case "https://rdr2coop-rooms.beese.workers.dev/v1/rooms":
					calls++
					status, body = tc.reserve, `{"rooms":[{"name":"Test","address":"8.8.8.8","port":27460,"max":4,"version":14}]}`
				default:
					t.Error(req.URL)
				}
				if req.Method != "GET" {
					t.Error(req.Method)
				}
				return &http.Response{StatusCode: status, Body: io.NopCloser(strings.NewReader(body))}, nil
			})}
			var out strings.Builder
			err := writeRooms(context.Background(), u, &out)
			if err != nil || calls > 1 || (calls == 1) != (tc.reserve != 0) || !strings.HasPrefix(out.String(), tc.want) || (tc.want == "" && out.Len() != 0) {
				t.Fatalf("reserve calls=%d output=%q error=%v", calls, out.String(), err)
			}
		})
	}
}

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

func TestBothDirectories(t *testing.T) {
	const code = "AAAAAAAAAAAAAAAAAAAAAA"
	const udp = "udp 203.0.113.42 27460 14 1 4 false U1VQRVJURVNU\n"
	const peer = "room " + code + " 1 true VGVzdA\n"
	for _, tc := range []struct {
		fail string
		want string
	}{
		{"", peer + udp},
		{"/v1/online", "unavailable p2p\n" + udp},
		{"/v1/rooms", "unavailable udp\n" + peer},
		{"both", ""},
	} {
		t.Run(tc.fail, func(t *testing.T) {
			srv := httptest.NewTLSServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
				switch {
				case tc.fail == "both" || r.URL.Path == tc.fail:
					w.WriteHeader(404)
				case r.URL.Path == "/v1/online":
					w.Write([]byte(`[{"name":"Test","code":"` + code + `","players":1,"locked":true}]`))
				case r.URL.Path == "/v1/rooms":
					w.Write([]byte(`{"rooms":[
						{"name":"SUPERTEST","address":"203.0.113.42","port":27460,"players":1,"max":4,"version":14},
						{"name":"invalid","address":"127.0.0.1","port":27460,"players":1,"max":4,"version":14}
					]}`))
				default:
					t.Errorf("unexpected path %s", r.URL.Path)
				}
			}))
			defer srv.Close()
			prev := httpClient
			httpClient = srv.Client()
			defer func() { httpClient = prev }()
			u, _ := url.Parse("wss" + strings.TrimPrefix(srv.URL, "https"))
			var got strings.Builder
			err := writeRooms(context.Background(), u, &got)
			if (err != nil) != (tc.fail == "both") || got.String() != tc.want {
				t.Fatalf("got %q, err=%v", got.String(), err)
			}
		})
	}
}
