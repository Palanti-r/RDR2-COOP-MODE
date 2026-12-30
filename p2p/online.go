package main

import (
	"context"
	"crypto/tls"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net"
	"net/http"
	"net/netip"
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

const defaultSignalURL = "wss://192.144.12.248"
const reserveDirectoryHost = "rdr2coop-rooms.beese.workers.dev"

var errDirectoryOffline = errors.New("directory offline")

func origin() *url.URL {
	raw := os.Getenv("RDR2COOP_SIGNAL_URL")
	if raw == "" {
		raw = defaultSignalURL
	}
	u, err := url.Parse(raw)
	if err != nil || u.Scheme != "wss" || u.Hostname() == "" || u.User != nil || u.RawQuery != "" || u.Fragment != "" {
		return nil
	}
	u.Path = strings.TrimSuffix(u.Path, "/")
	return u
}

var httpClient = &http.Client{CheckRedirect: func(*http.Request, []*http.Request) error { return http.ErrUseLastResponse }}

type directRoom struct {
	Name, Address               string
	Players, Max, Port, Version int
	HasPassword                 bool
}

func fetchDirectory(ctx context.Context, u *url.URL, path string, target any) error {
	req, err := http.NewRequestWithContext(ctx, "GET", "https://"+u.Host+u.EscapedPath()+path, nil)
	if err != nil {
		return err
	}
	res, err := httpClient.Do(req)
	if err != nil {
		var op *net.OpError
		if errors.As(err, &op) || errors.Is(err, io.EOF) {
			return errDirectoryOffline
		}
		return err
	}
	defer res.Body.Close()
	if res.StatusCode >= 500 && res.StatusCode < 600 {
		return errDirectoryOffline
	}
	if res.StatusCode != 200 {
		return fmt.Errorf("directory unavailable")
	}
	return json.NewDecoder(io.LimitReader(res.Body, 512*1024)).Decode(target)
}

func browse(ctx context.Context, u *url.URL) error {
	return writeRooms(ctx, u, os.Stdout)
}

func writeRooms(ctx context.Context, u *url.URL, out io.Writer) error {
	ctx, cancel := context.WithTimeout(ctx, 8*time.Second)
	defer cancel()
	var rooms []onlineRoom
	var direct struct{ Rooms []directRoom }
	done := make(chan error, 1)
	go func() { done <- fetchDirectory(ctx, u, "/v1/online", &rooms) }()
	// Leave time within the shared browser deadline for a read-only retry.
	primary := ctx
	useReserve := u.String() == defaultSignalURL
	if useReserve {
		var stop context.CancelFunc
		primary, stop = context.WithTimeout(ctx, 5*time.Second)
		defer stop()
	}
	udpErr := fetchDirectory(primary, u, "/v1/rooms", &direct)
	if useReserve && ctx.Err() == nil && (errors.Is(udpErr, errDirectoryOffline) || errors.Is(udpErr, context.DeadlineExceeded)) {
		direct.Rooms = nil
		udpErr = fetchDirectory(ctx, &url.URL{Host: reserveDirectoryHost}, "/v1/rooms", &direct)
		if udpErr == nil {
			fmt.Fprintln(out, "reserve udp")
		}
	}
	peerErr := <-done
	if peerErr != nil && udpErr != nil {
		return fmt.Errorf("both directories unavailable")
	}
	if peerErr != nil {
		fmt.Fprintln(out, "unavailable p2p")
		rooms = nil
	}
	if udpErr != nil {
		fmt.Fprintln(out, "unavailable udp")
		direct.Rooms = nil
	}
	for _, item := range rooms {
		if _, err := newRoom(item.Code); err != nil || len(item.Name) > 128 || item.Name == "" || item.Players < 1 || item.Players > 4 {
			continue
		}
		fmt.Fprintf(out, "room %s %d %t %s\n", item.Code, item.Players, item.Locked, encoding.EncodeToString([]byte(item.Name)))
	}
	for _, item := range direct.Rooms {
		ip, err := netip.ParseAddr(item.Address)
		if err != nil || !ip.Is4() || !ip.IsGlobalUnicast() || ip.IsPrivate() ||
			item.Port < 1024 || item.Port > 65535 || item.Version < 1 || item.Players < 0 ||
			item.Players > item.Max || item.Max < 1 || item.Max > 255 ||
			len(item.Name) > 128 || strings.TrimSpace(item.Name) == "" || strings.ContainsAny(item.Name, "\r\n\x00") {
			continue
		}
		fmt.Fprintf(out, "udp %s %d %d %d %d %t %s\n", ip, item.Port, item.Version, item.Players, item.Max,
			item.HasPassword, encoding.EncodeToString([]byte(item.Name)))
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

// Never print the raw dial error: it can contain the private room URL.
func signalFailure(res *http.Response, err error) string {
	if res != nil {
		return fmt.Sprintf("WebSocket handshake HTTP %d", res.StatusCode)
	}
	var cert *tls.CertificateVerificationError
	var dns *net.DNSError
	var network net.Error
	switch {
	case errors.As(err, &cert):
		return "TLS certificate verification failed"
	case errors.As(err, &dns):
		return "DNS lookup failed"
	case errors.Is(err, context.DeadlineExceeded), errors.As(err, &network) && network.Timeout():
		return "Listener connection timed out"
	default:
		return "WebSocket connection failed"
	}
}

func openRoom(ctx context.Context, u *url.URL, r room, role string, h http.Header, b *bridge) *websocket.Conn {
	dial, stop := context.WithTimeout(ctx, 8*time.Second)
	defer stop()
	c, res, err := websocket.Dial(dial, u.String()+r.path+"?role="+role, &websocket.DialOptions{HTTPClient: httpClient, HTTPHeader: h})
	if err != nil {
		fmt.Println("signal-error", signalFailure(res, err))
		if res != nil && res.StatusCode == 429 {
			fmt.Println("limited")
		} else if res != nil && res.StatusCode == 403 {
			fmt.Println("denied")
		} else if res != nil && res.StatusCode == 404 {
			fmt.Println("missing")
		} else if res != nil && res.StatusCode == 409 {
			fmt.Println("full")
		} else {
			fmt.Println("offline")
		}
		return nil
	}
	if (h.Get("X-Coop-Code") != "" && res.Header.Get("X-Coop-Online") != "1") ||
		(h.Get("X-Coop-Routes") == "1" && res.Header.Get("X-Coop-Routes") != "1") {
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
