package main

import (
	"bufio"
	"bytes"
	"context"
	"encoding/pem"
	"net"
	"net/http"
	"net/http/httptest"
	"os"
	"os/exec"
	"strings"
	"testing"
	"time"

	"github.com/coder/websocket"
)

// The Linux packaging job builds the real host binary before running this test.
func TestPythonMockHost(t *testing.T) {
	if os.Getenv("TEST_MOCK_HOST") != "1" {
		t.Skip("requires Linux mock host package")
	}
	ctx, cancel := context.WithTimeout(context.Background(), 40*time.Second)
	defer cancel()
	sockets := make(chan *websocket.Conn, 1)
	srv := httptest.NewTLSServer(http.HandlerFunc(func(w http.ResponseWriter, req *http.Request) {
		if req.URL.Query().Get("role") != "host" || req.Header.Get("X-Coop-Code") != "" {
			t.Error("expected private host")
		}
		c, err := websocket.Accept(w, req, nil)
		if err == nil {
			sockets <- c
		}
	}))
	defer srv.Close()
	cert := t.TempDir() + "/test.pem"
	if err := os.WriteFile(cert, pem.EncodeToMemory(&pem.Block{Type: "CERTIFICATE", Bytes: srv.Certificate().Raw}), 0600); err != nil {
		t.Fatal(err)
	}
	cmd := exec.CommandContext(ctx, "python3", "../server/mock_server.py", "--webrtc", "--password", "", "--name", "SUPERTEST", "--list-server", srv.URL)
	cmd.Env = append(os.Environ(), "SSL_CERT_FILE="+cert)
	cmd.Stderr = os.Stderr
	stdout, err := cmd.StdoutPipe()
	if err != nil {
		t.Fatal(err)
	}
	if err = cmd.Start(); err != nil {
		t.Fatal(err)
	}
	defer func() {
		cmd.Process.Signal(os.Interrupt)
		cmd.Wait()
	}()
	scan := bufio.NewScanner(stdout)
	var token string
	for scan.Scan() {
		if _, value, ok := strings.Cut(scan.Text(), "Invite: R2-"); ok {
			token = value
			break
		}
	}
	r, err := newRoom(token)
	if err != nil {
		t.Fatal("host invite missing", err)
	}
	c := <-sockets
	defer c.CloseNow()
	local, err := net.ListenPacket("udp4", "127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	dst := local.LocalAddr()
	local.Close()
	events := make(chan string, 8)
	b := bridge{game: dst.String(), announce: func(event string) { events <- event }}
	pc, err := b.peer(ctx)
	if err != nil {
		t.Fatal(err)
	}
	defer pc.Close()
	offer, err := describe(ctx, pc, true)
	if err != nil {
		t.Fatal(err)
	}
	msg := r.seal(signal{strings.Repeat("a", 32), offer})
	if err = c.Write(ctx, websocket.MessageText, []byte(msg)); err != nil {
		t.Fatal(err)
	}
	_, raw, err := c.Read(ctx)
	if err != nil {
		t.Fatal(err)
	}
	answer, ok := r.unpack(string(raw))
	if !ok || pc.SetRemoteDescription(answer.SDP) != nil {
		t.Fatal("invalid answer")
	}
	select {
	case event := <-events:
		if event != "direct" {
			t.Fatal(event)
		}
	case <-ctx.Done():
		t.Fatal("connection timeout")
	}
	game, err := net.ListenPacket("udp4", "127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	defer game.Close()
	query := make([]byte, 160)
	copy(query, "RDCQ")
	buf := make([]byte, 512)
	for range 5 {
		game.SetDeadline(time.Now().Add(time.Second))
		game.WriteTo(query, dst)
		n, _, err := game.ReadFrom(buf)
		if err == nil && n >= 10 && string(buf[:4]) == "RDCA" && buf[8] == 1 && bytes.Contains(buf[:n], []byte("SUPERTEST")) {
			return
		}
	}
	t.Fatal("mock room did not reply through WebRTC")
}
