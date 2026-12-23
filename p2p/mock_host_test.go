package main

import (
	"bufio"
	"bytes"
	"context"
	"crypto/hmac"
	"crypto/rsa"
	"crypto/sha256"
	"crypto/tls"
	"crypto/x509"
	"encoding/base64"
	"encoding/binary"
	"encoding/hex"
	"encoding/pem"
	"errors"
	"io"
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
	t.Run("game", func(t *testing.T) { runPythonHost(t, false) })
	if os.Getenv("TEST_MOCK_MUMBLE") == "1" {
		t.Run("voice", func(t *testing.T) { runPythonHost(t, true) })
	}
}

func runPythonHost(t *testing.T, voice bool) {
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
	if voice {
		cmd.Args = append(cmd.Args, "--mumble")
	}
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
	if voice {
		listener, err := net.Listen("tcp4", "127.0.0.1:0")
		if err != nil {
			t.Fatal(err)
		}
		b.voice = listener.Addr().String()
		listener.Close()
	}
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
	if voice {
		checkMumble(t, b.voice, token)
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

// Match the launcher's private room, verify the session certificate and log
// in through the guest TCP proxy before probing game traffic on the same peer.
func checkMumble(t *testing.T, addr, token string) {
	t.Helper()
	game := sha256.Sum256([]byte("coop-game:" + token))
	mac := hmac.New(sha256.New, []byte(strings.ToUpper(hex.EncodeToString(game[:16]))))
	mac.Write([]byte("RDR2Coop Voice 27460"))
	key := base64.StdEncoding.EncodeToString(mac.Sum(nil))
	derive := func(label string) string {
		h := hmac.New(sha256.New, []byte(key))
		h.Write([]byte(label))
		return strings.ToUpper(hex.EncodeToString(h.Sum(nil)))
	}
	raw, err := net.DialTimeout("tcp4", addr, 3*time.Second)
	if err != nil {
		t.Fatal(err)
	}
	defer raw.Close()
	raw.SetDeadline(time.Now().Add(8 * time.Second))
	conn := tls.Client(raw, &tls.Config{
		InsecureSkipVerify: true, // Session-bound certificate check below replaces public CA lookup.
		VerifyConnection: func(cs tls.ConnectionState) error {
			cert := cs.PeerCertificates[0]
			pub, ok := cert.PublicKey.(*rsa.PublicKey)
			if !ok || cert.Subject.CommonName != derive("Mumble server "+base64.StdEncoding.EncodeToString(x509.MarshalPKCS1PublicKey(pub))) ||
				time.Now().Before(cert.NotBefore) || time.Now().After(cert.NotAfter) {
				return errors.New("wrong Mumble session certificate")
			}
			return nil
		},
	})
	// Authenticate protobuf: username, password and Opus capability.
	auth := append([]byte{10, 4}, "Test"...)
	auth = append(auth, 18, 64)
	auth = append(auth, derive("Mumble login")...)
	auth = append(auth, 40, 1)
	if _, err := conn.Write(append([]byte{0, 2, 0, 0, 0, byte(len(auth))}, auth...)); err != nil {
		t.Fatal(err)
	}
	for range 64 {
		var header [6]byte
		if _, err := io.ReadFull(conn, header[:]); err != nil {
			t.Fatal(err)
		}
		switch binary.BigEndian.Uint16(header[:2]) {
		case 4:
			t.Fatal("Mumble rejected guest")
		case 5:
			return // ServerSync
		}
		if _, err := io.CopyN(io.Discard, conn, int64(binary.BigEndian.Uint32(header[2:]))); err != nil {
			t.Fatal(err)
		}
	}
	t.Fatal("missing Mumble ServerSync")
}
