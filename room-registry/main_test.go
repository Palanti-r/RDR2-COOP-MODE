package main

import (
	"encoding/json"
	"fmt"
	"net/http"
	"net/http/httptest"
	"net/netip"
	"strings"
	"testing"
	"time"
)

func call(s *registry, method, path, source, body string, headers map[string]string) *httptest.ResponseRecorder {
	req := httptest.NewRequest(method, path, strings.NewReader(body))
	req.RemoteAddr = source
	for k, v := range headers {
		req.Header.Set(k, v)
	}
	w := httptest.NewRecorder()
	s.ServeHTTP(w, req)
	return w
}
func payload(name string, port, players int) string {
	return fmt.Sprintf(`{"name":%q,"port":%d,"players":%d,"max":4,"version":13}`, name, port, players)
}
func expect(t *testing.T, w *httptest.ResponseRecorder, status int) {
	t.Helper()
	if w.Code != status {
		t.Fatalf("got %d want %d: %s", w.Code, status, w.Body.String())
	}
}
func listed(t *testing.T, s *registry) []room {
	t.Helper()
	w := call(s, "GET", "/v1/rooms", "127.0.0.1:1000", "", nil)
	expect(t, w, 200)
	var data struct {
		Rooms []room `json:"rooms"`
	}
	if err := json.Unmarshal(w.Body.Bytes(), &data); err != nil {
		t.Fatal(err)
	}
	if data.Rooms == nil {
		t.Fatal("rooms must be an array, even when empty")
	}
	return data.Rooms
}
func TestLifecycle(t *testing.T) {
	now := time.Unix(100, 0)
	s := newRegistry(func() time.Time { return now }, netip.Prefix{}, false)
	source := "8.8.8.8:40000"
	if len(listed(t, s)) != 0 {
		t.Fatal("not empty")
	}
	w := call(s, "POST", "/v1/announce", source, payload("Dutch", 27460, 1), nil)
	expect(t, w, 200)
	var reply struct {
		OK      bool   `json:"ok"`
		Address string `json:"address"`
		TTL     int    `json:"ttl"`
	}
	if err := json.Unmarshal(w.Body.Bytes(), &reply); err != nil || !reply.OK || reply.Address != "8.8.8.8" || reply.TTL != 180 {
		t.Fatal(w.Body.String())
	}
	now = now.Add(2 * time.Minute)
	expect(t, call(s, "POST", "/v1/announce", source, payload("Dutch", 27460, 3), nil), 200)
	now = now.Add(2 * time.Minute)
	rooms := listed(t, s)
	if len(rooms) != 1 || rooms[0].Players != 3 || rooms[0].Address != "8.8.8.8" {
		t.Fatalf("bad refresh: %+v", rooms)
	}
	now = now.Add(time.Minute)
	if len(listed(t, s)) != 0 {
		t.Fatal("room should expire at TTL")
	}
	expect(t, call(s, "POST", "/v1/announce", source, payload("Dutch", 27460, 1), nil), 200)
	expect(t, call(s, "POST", "/v1/remove", "9.9.9.9:50000", `{"port":27460}`, nil), 200)
	if len(listed(t, s)) != 1 {
		t.Fatal("other address removed room")
	}
	expect(t, call(s, "POST", "/v1/remove", source, `{"port":27460}`, nil), 200)
	if len(listed(t, s)) != 0 {
		t.Fatal("remove failed")
	}
}
func TestPasswordFlag(t *testing.T) {
	s := newRegistry(time.Now, netip.Prefix{}, false)
	source := "8.8.8.8:40000"
	for _, tc := range []struct {
		field string
		want  bool
	}{{"", true}, {`,"hasPassword":true`, true}, {`,"hasPassword":false`, false}} {
		body := strings.TrimSuffix(payload("Room", 27460, 0), "}") + tc.field + "}"
		expect(t, call(s, "POST", "/v1/announce", source, body, nil), 200)
		rooms := listed(t, s)
		if len(rooms) != 1 || rooms[0].HasPassword != tc.want {
			t.Fatalf("password flag: %+v", rooms)
		}
	}
}
func TestValidationAndLimit(t *testing.T) {
	s := newRegistry(time.Now, netip.Prefix{}, false)
	source := "8.8.8.8:40000"
	for _, body := range []string{"{", `null`, `{}`, payload("x", 80, 0), payload("x", 27460, 5), payload("", 27460, 1), payload("x", 27460, -1), `{"name":"x","port":27460,"max":4,"version":13}`, payload("x", 27460, 0) + " {}"} {
		expect(t, call(s, "POST", "/v1/announce", source, body, nil), 400)
	}
	for i := 0; i < 3; i++ {
		expect(t, call(s, "POST", "/v1/announce", source, payload("Room", 27460+i, i), nil), 200)
	}
	expect(t, call(s, "POST", "/v1/announce", source, payload("Fourth", 27463, 1), nil), 429)
	expect(t, call(s, "POST", "/v1/announce", source, payload("Refreshed", 27460, 4), nil), 200)
	rooms := listed(t, s)
	if len(rooms) != 3 || rooms[0].Name != "Refreshed" {
		t.Fatalf("bad limit/sort: %+v", rooms)
	}
	expect(t, call(s, "GET", "/v1/announce", source, "", nil), 405)
	expect(t, call(s, "GET", "/healthz", source, "", nil), 200)
	expect(t, call(s, "GET", "/unknown", source, "", nil), 404)
}
func TestSourceAddress(t *testing.T) {
	s := newRegistry(time.Now, netip.Prefix{}, false)
	for _, ip := range []string{"127.0.0.1", "10.0.0.1", "100.64.0.1", "169.254.1.1", "192.168.1.1", "203.0.113.1", "224.1.1.1"} {
		expect(t, call(s, http.MethodPost, "/v1/announce", ip+":1234", payload("Fake", 27460, 0), map[string]string{"X-Real-IP": "8.8.8.8", "CF-Connecting-IP": "8.8.8.8"}), 400)
	}
	expect(t, call(s, "POST", "/v1/announce", "8.8.8.8:1234", payload("Real", 27460, 0), map[string]string{"X-Real-IP": "9.9.9.9"}), 200)
	if listed(t, s)[0].Address != "8.8.8.8" {
		t.Fatal("untrusted header accepted")
	}
	proxy := newRegistry(time.Now, netip.MustParsePrefix("127.0.0.1/32"), false)
	expect(t, call(proxy, "POST", "/v1/announce", "127.0.0.1:1234", payload("Proxy", 27460, 0), nil), 400)
	expect(t, call(proxy, "POST", "/v1/announce", "127.0.0.1:1234", payload("Proxy", 27460, 0), map[string]string{"X-Real-IP": "9.9.9.9"}), 200)
	if listed(t, proxy)[0].Address != "9.9.9.9" {
		t.Fatal("trusted proxy ignored")
	}
	local := newRegistry(time.Now, netip.Prefix{}, true)
	expect(t, call(local, "POST", "/v1/announce", "127.0.0.1:1234", payload("Local", 27460, 0), nil), 200)
}
