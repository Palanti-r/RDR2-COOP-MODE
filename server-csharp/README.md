# Standalone C# network relay

This is an alternative to server/relay.py, not a second implementation of
the game protocol. The .NET 9 console project compiles the existing
src/Net/*.cs (the same Relay, RelayHost, Protocol and ServerLink sources
used by the game and its tests). No game or ScriptHook dependencies.

## Run

From the repository root, with the .NET 9 SDK installed:

```sh
dotnet publish server-csharp/RDR2Coop.Server.csproj -c Release -o /tmp/rdr2-relay
/tmp/rdr2-relay/RDR2Coop.Server --bind 127.0.0.1 --password-file /path/to/password.txt
```

On Windows use the published RDR2Coop.Server.exe instead. For Linux clients
on other machines bind 0.0.0.0 (the default), allow UDP 27460 through the
firewall and forward the port if necessary. Set RunServer=No, Server to
the server IP, Port=27460 and the matching Password in RDR2Coop.ini.
PreferHost=Yes for the player who prefers to host the story; first arrival
becomes host. Clients and server must have the same protocol version.

The CLI supports --port, --bind (IPv4 address), --name, --password-file
(or --password for testing), --public, --list-server, --status-file.
The room registry is optional. Public rooms announce at startup and every
60 seconds and remove their listing on graceful shutdown (best effort).
Status JSON is replaced every five seconds, with the Python-compatible
players, names, empty_since and updated fields. The parent directory must
exist and be writable. Authentication is the shared HMAC challenge, not
encrypted UDP traffic. Use a strong password on a public relay.

## Docker

Build from the repository root:

```sh
docker build -f server-csharp/Dockerfile -t rdr2coop-relay:csharp .
docker run --rm -p 27460:27460/udp \
  --mount type=bind,src=/absolute/path/password.txt,dst=/run/secrets/room,readonly \
  rdr2coop-relay:csharp --password-file /run/secrets/room
```

The password must be readable by the image's non-root user.

## Tests

```sh
dotnet run --project server-csharp-tests/RDR2Coop.Server.Tests.csproj -c Release
RDR2COOP_CSHARP_RELAY=/tmp/rdr2-relay/RDR2Coop.Server \
  dotnet run --project tests/NetTests.csproj -c Release
```

The first command exercises CLI validation, status file replacement,
registry JSON requests (mock HTTP handler), a real UDP handshake and LAN
discovery plus synchronized room snapshots. The second runs the existing
network suite against Python, the built-in relay and the separate C#
process (authentication, routing, keepalive/reconnect, host handover and
pause behavior). Run from the repo root; Python 3 is required for the
comparison. GitHub Actions runs both.

## Review and migration boundary

RelayHost accepts an optional bind address and exposes a synchronized
snapshot. Existing in-game callers use the same default bind address and
do not need any configuration change. Packet definitions and routing logic
are unchanged. The standalone wrapper uses an HTTP client with cancellation
and the existing protocol version, not a new game protocol.

This branch does not switch the existing Python systemd units, room agent,
mock server, or release packaging. Review and verify before deployment.
The Go relay branch is independent; do not merge both without deciding
which dedicated backend to maintain. For a permanent Linux migration,
publish the C# binary, change ExecStart to the executable and test the
service restrictions and room lifecycle on the target machine.
