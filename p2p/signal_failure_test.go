package main

import (
	"context"
	"crypto/tls"
	"errors"
	"net"
	"net/http"
	"net/url"
	"testing"
)

func TestSignalFailureDoesNotExposeRoomURL(t *testing.T) {
	for _, test := range []struct {
		cause error
		want  string
	}{
		{context.DeadlineExceeded, "Listener connection timed out"},
		{&net.DNSError{Name: "private"}, "DNS lookup failed"},
		{&tls.CertificateVerificationError{Err: errors.New("private")}, "TLS certificate verification failed"},
		{errors.New("private"), "WebSocket connection failed"},
	} {
		err := &url.Error{Op: "dial", URL: "wss://private/room/secret", Err: test.cause}
		if got := signalFailure(nil, err); got != test.want {
			t.Errorf("got %q, want %q", got, test.want)
		}
	}
	if got := signalFailure(&http.Response{StatusCode: 503}, nil); got != "WebSocket handshake HTTP 503" {
		t.Fatal(got)
	}
}
