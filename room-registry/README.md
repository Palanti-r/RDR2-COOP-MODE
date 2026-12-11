# Independent RDR2 Co-op room registry (Go)

An alternative to the upstream Cloudflare Worker. It is an HTTP directory, not the UDP game relay. It keeps its own room list; no upstream data is copied, and no existing client is redirected automatically.

## Run locally

Requires Go 1.23+.

```sh
cd room-registry
go test -race ./...
go run . --listen 127.0.0.1:8080 --allow-private
```

In another terminal:

```sh
curl -X POST http://127.0.0.1:8080/v1/announce \
  -H 'Content-Type: application/json' \
  -d '{"name":"Local Co-op","port":27460,"players":1,"max":4,"version":14}'
curl http://127.0.0.1:8080/v1/rooms
curl -X POST http://127.0.0.1:8080/v1/remove \
  -H 'Content-Type: application/json' -d '{"port":27460}'
```

Private registration is for local testing only. An announcement registers an address, but does not start or verify a UDP relay.

## API

| Method | Path | Purpose |
|---|---|---|
| GET | /v1/rooms | Return {"rooms":[...]} ordered by player count then name |
| POST | /v1/announce | Register/refresh source IPv4 + port |
| POST | /v1/remove | Remove source IPv4 + port |
| GET | /healthz | Liveness |

Announcements accept name, port, players, max, version and optional `hasPassword`. Omit the field for older announce clients; the registry treats it as protected. It is a display hint, not an authentication check. Existing optional ipv4 is ignored intentionally: only an actual source address or explicitly trusted reverse proxy is accepted. IPv6-only registration is not supported. Ports 1024–65535; 4 players max; 32 printable name characters; 3 rooms per address; 1000 rooms stored; 200 returned. Rooms expire after 180 seconds without a heartbeat. State is in memory; a restart empties the list until hosts reannounce (normally every 60 seconds). No passwords are sent to the registry.

## Public VPS deployment

Point an IPv4 DNS A record (for example rooms.example.com) at your VPS. Build the binary and run as a non-root service on loopback:

```sh
go build -o registry .
./registry --listen 127.0.0.1:8080 --trusted-proxy 127.0.0.1/32
```

Use a process supervisor (systemd or equivalent). Example Caddyfile:

```caddyfile
rooms.example.com {
    reverse_proxy 127.0.0.1:8080 {
        header_up X-Real-IP {remote_host}
    }
}
```

Replace the example domain. Allow TCP 80/443 for HTTPS; do not expose port 8080. The proxy must be directly internet-facing, overwrite X-Real-IP, and be the only trusted peer. If another CDN/load balancer is added, configure and verify the true client-IP trust chain before using it. Do not trust arbitrary forwarded headers. The relay's UDP port is independent.

```sh
curl https://rooms.example.com/v1/rooms
```

## Docker (local smoke test)

```sh
docker build -t rdr2-room-registry .
docker run --rm -p 127.0.0.1:8080:8080 rdr2-room-registry --allow-private
```

For production, use the HTTPS deployment above or a correctly isolated proxy/container network with the exact trusted proxy address configured. Do not enable private registration publicly.

## Connect the mod and relay

Use the real deployed URL (no /v1/rooms suffix) in scripts/RDR2Coop.ini:

```ini
[Coop]
ListServer=https://rooms.example.com
```

On a built-in host also set Public=Yes. For a dedicated relay:

```sh
python3 server/relay.py --password-file password.txt --public --list-server https://rooms.example.com
```

Run the Python command from the repository root. In the Windows launcher, add the same base URL under **Room registries** and select **Make primary** on the built-in host if this registry should receive announcements. Save settings, restart and refresh **F10 twice → Games**. The browser searches all configured registries plus LAN; removing all URLs selects LAN-only discovery. Dedicated relays announce to the single URL supplied by their CLI. The upstream Worker stays the default unless configured otherwise.

## Limitations

This directory does not test UDP reachability, traverse NAT, authenticate room ownership beyond source IP, or preserve rooms across restart. Use a strong private room password; a public room exposes its address. Shared public IP users share the same room quota. Public deployments should add ingress rate limiting and monitoring. This independent implementation does not reproduce the upstream word filter.
