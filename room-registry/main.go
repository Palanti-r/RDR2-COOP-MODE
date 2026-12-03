package main

import (
 "context"
 "encoding/json"
 "errors"
 "flag"
 "fmt"
 "io"
 "log/slog"
 "net"
 "net/http"
 "net/netip"
 "os"
 "os/signal"
 "sort"
 "strings"
 "sync"
 "syscall"
 "time"
 "unicode"
)

const (
 ttl = 3*time.Minute
 maxRooms = 1000
 maxPerIP = 3
 maxResults = 200
)

type room struct {
 Name string `json:"name"`
 Address string `json:"address"`
 Port int `json:"port"`
 Players int `json:"players"`
 Max int `json:"max"`
 Version int `json:"version"`
 HasPassword bool `json:"hasPassword"`
 Seen time.Time `json:"-"`
}

type announcement struct {
 Name string `json:"name"`
 Port int `json:"port"`
 Players *int `json:"players"`
 Max int `json:"max"`
 Version int `json:"version"`
 HasPassword *bool `json:"hasPassword"`
}

type registry struct {
 mu sync.Mutex
 rooms map[netip.AddrPort]room
 now func() time.Time
 trustedProxy netip.Prefix
 allowPrivate bool
}

func newRegistry(now func() time.Time, proxy netip.Prefix, allowPrivate bool) *registry {
 return &registry{rooms: make(map[netip.AddrPort]room), now:now, trustedProxy:proxy, allowPrivate:allowPrivate}
}

func publicIPv4(ip netip.Addr) bool {
 if !ip.Is4() || !ip.IsGlobalUnicast() || ip.IsPrivate() { return false }
 for _, p := range []string{"0.0.0.0/8","100.64.0.0/10","192.0.0.0/24","192.0.2.0/24","198.18.0.0/15","198.51.100.0/24","203.0.113.0/24","240.0.0.0/4"} {
  if netip.MustParsePrefix(p).Contains(ip) { return false }
 }
 return true
}

func (s *registry) clientIP(r *http.Request) (netip.Addr, bool) {
 host, _, err := net.SplitHostPort(r.RemoteAddr)
 if err != nil { return netip.Addr{}, false }
 ip, err := netip.ParseAddr(host)
 if err != nil { return netip.Addr{}, false }
 ip = ip.Unmap()
 // Forwarding headers are ignored unless the TCP peer is an explicitly trusted proxy.
 // The proxy must replace this header with one verified client address.
 if s.trustedProxy.IsValid() && s.trustedProxy.Contains(ip) {
  ip, err = netip.ParseAddr(strings.TrimSpace(r.Header.Get("X-Real-IP")))
  if err != nil { return netip.Addr{}, false }
  ip = ip.Unmap()
 }
 return ip, publicIPv4(ip) || (s.allowPrivate && ip.Is4() && (ip.IsPrivate() || ip.IsLoopback()))
}

func cleanName(name string) string {
 name = strings.TrimSpace(strings.Map(func(r rune) rune {
  if !unicode.IsPrint(r) || r == '~' { return -1 }
  return r
 },name))
 runes := []rune(name)
 if len(runes)>32 { runes=runes[:32] }
 return string(runes)
}

func (s *registry) sweep(now time.Time) {
 for k,v := range s.rooms { if now.Sub(v.Seen)>=ttl { delete(s.rooms,k) } }
}

func respond(w http.ResponseWriter,status int,data any) {
 w.Header().Set("Content-Type","application/json")
 w.Header().Set("Cache-Control","no-store")
 w.WriteHeader(status)
 _=json.NewEncoder(w).Encode(data)
}
func fail(w http.ResponseWriter,status int,msg string) { respond(w,status,map[string]string{"error":msg}) }

func (s *registry) ServeHTTP(w http.ResponseWriter,r *http.Request) {
 switch r.URL.Path {
 case "/healthz":
  if r.Method!=http.MethodGet { fail(w,405,"method not allowed"); return }
  respond(w,200,map[string]bool{"ok":true})
 case "/v1/rooms":
  if r.Method!=http.MethodGet { fail(w,405,"method not allowed"); return }
  s.mu.Lock()
  s.sweep(s.now())
  rooms:=make([]room,0,len(s.rooms))
  for _,v:=range s.rooms { rooms=append(rooms,v) }
  s.mu.Unlock()
  sort.Slice(rooms,func(i,j int)bool{
   a,b:=rooms[i],rooms[j]
   if a.Players!=b.Players { return a.Players>b.Players }
   if a.Name!=b.Name { return a.Name<b.Name }
   if a.Address!=b.Address { return a.Address<b.Address }
   return a.Port<b.Port
  })
  if len(rooms)>maxResults { rooms=rooms[:maxResults] }
  respond(w,200,map[string][]room{"rooms":rooms})
 case "/v1/announce","/v1/remove":
  if r.Method!=http.MethodPost { fail(w,405,"method not allowed"); return }
  ip,ok:=s.clientIP(r)
  if !ok { fail(w,400,"a reachable IPv4 source address is required"); return }
  r.Body=http.MaxBytesReader(w,r.Body,4096)
  defer r.Body.Close()
  var body announcement
  d:=json.NewDecoder(r.Body)
  if d.Decode(&body)!=nil { fail(w,400,"bad request"); return }
  var trailing any
  if d.Decode(&trailing)!=io.EOF { fail(w,400,"bad request"); return }
  if body.Port<1024 || body.Port>65535 { fail(w,400,"bad port"); return }
  key:=netip.AddrPortFrom(ip,uint16(body.Port))
  s.mu.Lock()
  defer s.mu.Unlock()
  now:=s.now()
  s.sweep(now)
  if r.URL.Path=="/v1/remove" {
   delete(s.rooms,key)
   respond(w,200,map[string]bool{"ok":true})
   return
  }
  name:=cleanName(body.Name)
  if name=="" || body.Max<1 || body.Max>4 || body.Players==nil || *body.Players<0 || *body.Players>body.Max || body.Version<1 || body.Version>100000 {
   fail(w,400,"bad room"); return
  }
  if _,ok:=s.rooms[key]; !ok {
   if len(s.rooms)>=maxRooms { fail(w,503,"the list is full"); return }
   count:=0
   for k:=range s.rooms { if k.Addr()==ip { count++ } }
   if count>=maxPerIP { fail(w,429,"too many rooms from this address"); return }
  }
  // Legacy announcements came only from password-protected servers.
  hasPassword:=body.HasPassword==nil || *body.HasPassword
  s.rooms[key]=room{Name:name,Address:ip.String(),Port:body.Port,Players:*body.Players,Max:body.Max,Version:body.Version,HasPassword:hasPassword,Seen:now}
  respond(w,200,map[string]any{"ok":true,"address":ip.String(),"ttl":int(ttl.Seconds())})
 default: fail(w,404,"not found")
 }
}

func main() {
 addr:=flag.String("listen",":8080","HTTP listen address")
 proxy:=flag.String("trusted-proxy","","trusted reverse proxy CIDR; accepts its X-Real-IP")
 private:=flag.Bool("allow-private",false,"allow private and loopback IPv4 registrations for local testing only")
 flag.Parse()
 var prefix netip.Prefix
 if *proxy!="" {
  var err error
  prefix,err=netip.ParsePrefix(*proxy)
  if err!=nil || prefix.Bits()==0 { slog.Error("invalid trusted proxy CIDR"); os.Exit(2) }
 }
 if *private { slog.Warn("private registration enabled; use only for local testing") }
 registry:=newRegistry(time.Now,prefix,*private)
 server:=&http.Server{Addr:*addr,Handler:registry,ReadHeaderTimeout:5*time.Second,ReadTimeout:10*time.Second,WriteTimeout:10*time.Second,IdleTimeout:30*time.Second,MaxHeaderBytes:8192}
 ctx,stop:=signal.NotifyContext(context.Background(),os.Interrupt,syscall.SIGTERM)
 defer stop()
 go func(){
  <-ctx.Done()
  shutdown,cancel:=context.WithTimeout(context.Background(),5*time.Second)
  defer cancel()
  if err:=server.Shutdown(shutdown);err!=nil { slog.Error("shutdown","error",err) }
 }()
 slog.Info("room registry listening","address",*addr)
 if err:=server.ListenAndServe();err!=nil && !errors.Is(err,http.ErrServerClosed) { fmt.Fprintln(os.Stderr,err);os.Exit(1) }
}
