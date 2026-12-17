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

On Windows use the published RDR2Coop.Server.exe instead. For clients
on other machines bind 0.0.0.0 (the default), allow UDP 27460 through the
firewall and forward the port if necessary. Set RunServer=No, Server to
the server IP, Port=27460 and the matching Password in RDR2Coop.ini.
PreferHost=Yes for the player who prefers to host the story; first arrival
becomes host. Use protocol 14 on clients and this relay. Clients using protocol 13 cannot join.

See [password cooldowns](../server/README-SERVER.md#password-cooldowns) for
`--max-login-attempts`, `--login-window` and `--login-ban-duration`.

The CLI supports --port, --bind (IPv4 address), --name, --password-file
(or --password for testing), --public, --list-server, --status-file.
The room registry is optional and separate from UDP connectivity. The C# CLI does not accept Python's `--public-ip` flag. For the existing systemd deployment, see the [Python relay guide](../server/README-SERVER.md). Public rooms announce at startup and every
60 seconds and remove their listing on graceful shutdown (best effort).
Status JSON is replaced every five seconds, with the Python-compatible
players, names, empty_since and updated fields. The parent directory must
exist and be writable. Authentication is the shared HMAC challenge, not
encrypted UDP traffic. Use a strong password on a public relay.

## Managed voice

Install Mumble Server 1.5 on PATH and add `--mumble` to the relay command.

```sh
/tmp/rdr2-relay/RDR2Coop.Server --password-file /path/to/password.txt --mumble
```

The relay starts and stops its own voice process. Use `--mumble-port` to
override TCP 64738. See [managed voice](../server/README-SERVER.md#managed-voice)
for firewall and launcher settings. The stock Docker image requires adding
Mumble Server 1.5 and publishing the TCP port to use this option.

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

## Deployment boundary

The C# service shares the game's network code. Its optional bind address and
synchronized status snapshot do not introduce new wire fields. The existing
Python systemd units, room agent and mock server still run Python. The Windows
player ZIP is distinct from this server build. For a permanent C# deployment,
configure a separate service or container and verify authentication, UDP
reachability, registry refresh/removal and host handover before switching users.
