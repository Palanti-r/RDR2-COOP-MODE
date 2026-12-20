package main

import (
	"context"
	"encoding/json"
	"fmt"
	"io"
	"net"
	"net/http"
	"net/url"
	"os"
	"strings"
	"time"
	"unicode/utf8"

	"github.com/coder/websocket"
	"github.com/pion/webrtc/v4"
)

type onlineRoom struct {
	Code    string
	Name    string
	Locked  bool
	Players int
}

func origin() *url.URL {
	raw := os.Getenv("RDR2COOP_SIGNAL_URL")
	if raw == "" {
		raw = "wss://192.144.12.248"
	}
	u, err := url.Parse(raw)
	if err != nil || u.Scheme != "wss" || u.Hostname() == "" || u.User != nil || u.RawQuery != "" || u.Fragment != "" {
		return nil
	}
	u.Path = strings.TrimSuffix(u.Path, "/")
	return u
}

var httpClient = &http.Client{CheckRedirect: func(*http.Request, []*http.Request) error { return http.ErrUseLastResponse }}

func browse(ctx context.Context, u *url.URL) error {
	ctx, cancel := context.WithTimeout(ctx, 8*time.Second)
	defer cancel()
	req, err := http.NewRequestWithContext(ctx, "GET", "https://"+u.Host+u.EscapedPath()+"/v1/online", nil)
	if err != nil {
		return err
	}
	res, err := httpClient.Do(req)
	if err != nil {
		return err
	}
	defer res.Body.Close()
	if res.StatusCode != 200 {
		return fmt.Errorf("directory unavailable")
	}
	var rooms []onlineRoom
	if err = json.NewDecoder(io.LimitReader(res.Body, 512*1024)).Decode(&rooms); err != nil {
		return err
	}
	for _, item := range rooms {
		if _, err := newRoom(item.Code); err != nil || len(item.Name) > 128 || item.Name == "" || item.Players < 1 || item.Players > 4 {
			continue
		}
		fmt.Printf("room %s %d %t %s\n", item.Code, item.Players, item.Locked, encoding.EncodeToString([]byte(item.Name)))
	}
	return nil
}

func listing(line string) (http.Header, error) {
	h := make(http.Header)
	if line == "-" {
		return h, nil
	}
	fields := strings.Fields(line)
	if len(fields) != 3 || (fields[1] != "0" && fields[1] != "1") {
		return nil, fmt.Errorf("invalid listing")
	}
	if _, err := newRoom(fields[0]); err != nil {
		return nil, err
	}
	name, err := encoding.DecodeString(fields[2])
	if err != nil || len(name) > 128 || len(name) == 0 || !utf8.Valid(name) {
		return nil, fmt.Errorf("invalid room name")
	}
	h.Set("X-Coop-Code", fields[0])
	h.Set("X-Coop-Locked", fields[1])
	h.Set("X-Coop-Name", fields[2])
	return h, nil
}

func openRoom(ctx context.Context, u *url.URL, r room, role string, h http.Header, b *bridge) *websocket.Conn {
	dial, stop := context.WithTimeout(ctx, 8*time.Second)
	defer stop()
	c, res, err := websocket.Dial(dial, u.String()+r.path+"?role="+role, &websocket.DialOptions{HTTPClient: httpClient, HTTPHeader: h})
	if err != nil {
		if res != nil && res.StatusCode == 404 {
			fmt.Println("missing")
		} else if res != nil && res.StatusCode == 409 {
			fmt.Println("full")
		} else {
			fmt.Println("offline")
		}
		return nil
	}
	if h.Get("X-Coop-Code") != "" && res.Header.Get("X-Coop-Online") != "1" {
		c.CloseNow()
		fmt.Println("upgrade")
		return nil
	}
	user, pass := res.Header.Get("X-Coop-Turn-User"), res.Header.Get("X-Coop-Turn-Password")
	if user != "" && pass != "" && os.Getenv("RDR2COOP_TURN_URL") == "" {
		addr := "turn:" + net.JoinHostPort(u.Hostname(), "3478")
		b.config.ICEServers = append(b.config.ICEServers, webrtc.ICEServer{URLs: []string{addr + "?transport=udp", addr + "?transport=tcp"}, Username: user, Credential: pass})
	}
	if len(b.config.ICEServers) > 1 {
		fmt.Println("turn")
	}
	return c
}
