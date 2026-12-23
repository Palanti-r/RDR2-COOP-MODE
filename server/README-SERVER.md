# Choose and run a dedicated relay

## Linux WebRTC mock host

Use this to test the Windows Online Co-op launcher from a second computer without a second game installation. Linux x86-64, Python 3.10+ and the native Linux peer are required. MockStatic does not simulate story or speak. The mock listens only on 127.0.0.1:27460. Stop any previous mock on that port.

Unzip the **Linux WebRTC mock host** Actions artifact, extract the tarball into its own folder and run there. Alternatively, in a source checkout with the Go toolchain from p2p/go.mod, run `cd server` then `(cd ../p2p && CGO_ENABLED=0 go build -mod=readonly -o ../server/RDR2CoopPeer .)`.

```bash
python3 mock_server.py --mock-host --webrtc --name SUPERTEST
```

For optional voice, add `--mumble` to the WebRTC command. Install Mumble Server 1.5 and OpenSSL on the mock PC. Leave TCP and UDP port 64738 free on loopback. A standalone system service may already own the port. Run as your regular user. The mock creates a temporary local voice server with session credentials and stops it on exit. If the requested server fails, the test stops. Omit the flag for game only.

```bash
python3 mock_server.py --webrtc --mock-host --mumble --name SUPERTEST
```

Connect through Online Co-op with voice enabled. Two real guests are needed to talk to each other. No port forwarding is required for voice.

Enter a password (12–128 characters) or press Enter for a private invite without a password. Keep the printed R2- invite private. In **Connection → Online Co-op** paste it, enter the matching password and click **Join room**. Wait for Connected before starting Story Mode. Keep the launcher open. Use HostWorld=No. Stand on flat ground for MockStatic. Stop with Ctrl+C.

For a password-protected public **P2P** listing, append `--public` and set a strong password at the prompt. Select the P2P entry in Browse rooms. This uses WebSocket signaling, never the direct UDP directory. Use `--list-server https://hostname` to override the default signaling origin on the mock. The launcher must use the same origin.

DIRECT means peer-to-peer, RELAYED means TURN. TURN available alone does not identify the chosen route. Direct connections may reveal addresses to peers. Use separate internet connections to test NAT traversal. Signaling still requires a reachable listener, and restrictive NAT can require TURN. No UPnP or port forwarding is requested.

The host's game can run the built-in relay for most groups. A dedicated relay
keeps one room (up to four players) reachable while the story host's game is
closed. It forwards UDP traffic; it does not run RDR2, simulate the story or
save progress.

| Option | Use it for |
| --- | --- |
| Built-in relay | Host directly from the game; see the [player guide](../GUIDE.md#start-a-co-op-session). |
| Python relay | Run on a spare computer or a VPS, including the existing Linux systemd setup. |
| [Standalone C# relay](../server-csharp/README.md) | Run the same relay logic as the C# game build in a .NET 9 process or container. |
| [Go room registry](../room-registry/README.md) | Optional HTTP(S) room discovery. It does not forward game traffic. |

Use protocol 14 clients and relays. Keep all clients on the same mod build
for gameplay testing.

## Password cooldowns

All three game relays limit new joins by source IP. By default, the fifth
through ninth wrong passwords in a rolling five-minute window each cause
a five-second pause. The tenth starts a 15-minute lockout. Another full
lockout within an hour after the first expires lasts at least one hour.
Successful authentication clears that IP's history. Blocked retries don't
extend the timer. Existing players stay connected.

| Dedicated relay flag (Python and C#) | Built-in host key under `[Net]` | Default | Range |
| --- | --- | --- | --- |
| `--max-login-attempts` | `MaxLoginAttempts` | 10 | 1–100 |
| `--login-window` | `LoginWindow` | 300 seconds | 1–86400 |
| `--login-ban-duration` | `LoginBanDuration` | 900 seconds | 1–86400 |

Allow enough time for the five-second pauses to fit within a custom window.
For example, the default ten failures require at least 25 seconds between
the first and last attempts. Restart the relay to apply changes.

The launcher **Test connection** shows the remaining seconds at the time of
the test. Discovery and malformed or expired replies do not count as failures.
Only a failed password proof against a current challenge counts. Logs include
the source IP and cooldown duration without the password.

Players sharing an IP share the cooldown. The history is in memory and resets
on restart. Each room tracks up to 4096 IPs. At capacity, new IPs retain the
separate Hello rate limit until entries expire. UDP source IPs can be spoofed.
Use a strong, unique room password. Mumble has separate login controls.

## Managed voice

Use `--mumble` to run a private Mumble process with the relay. Without the flag
the relay runs alone. Install Mumble Server **1.5** on the VPS and make sure
`mumble-server --version` works under the service account. Python also needs
the `openssl` command. Run the relay as an unprivileged user. Disable any
standalone Mumble service occupying the chosen port or choose another port.

```sh
python3 server/relay.py --password-file password.txt --mumble
```

For systemd, run `sudo ./setup-server.sh` from the server directory. After
choosing the game port, answer **y** to start Mumble with the relay or **n**
for game only. Enter keeps the installed unit's voice setting (off on a new
install). You can keep your current room password at the next prompt.

`sudo ./setup-server.sh --mumble` skips the voice question and enables voice.
Both setup paths install the unit and restart the relay. A custom `ExecStart`
from `systemctl edit` can override this setting. Check the effective command
with `systemctl show rdr2coop-relay -p ExecStart` after setup.

Use `sudo systemctl stop rdr2coop-relay` to stop
both. Check logs with `journalctl -u rdr2coop-relay`. The update-only command
preserves the existing unit and installs the launcher helper at
`/opt/rdr2coop/voice-control`. Use the full updated server directory, including
`voice-control.sh`. The launcher uses SSH and sudo to set the managed voice
preference in `/etc/systemd/system/rdr2coop-relay.service.d/60-rdr2coop-voice.conf`.
This overrides the original `--mumble` setting and leaves custom arguments intact.
Reconfiguring through setup replaces this preference with the setup selection.
Managed status describes the startup setting. Test voice login separately.
Standalone controls only start or stop `mumble-server.service`. Never run both
on the same port. The launcher does not change firewall rules or install Mumble.

If Mumble exits when a player connects and the kernel reports `SIGSYS` for
`sched_setscheduler` (syscall 144 on x86-64), rerun
`sudo ./setup-server.sh --mumble` to regenerate the unit. This restarts the
game relay, so wait until players disconnect. Back up any custom unit settings
first. The managed voice unit allows this one call after the resource filter
and keeps `RestrictRealtime=yes`. Game-only installations keep the original
filter. Verify that TCP 64738 stays open after a player joins voice.

Allow **TCP 64738** and **UDP 27460** through the VPS and provider firewalls.
Use `--mumble-port 64739` to change the voice port, and set it on each client.
Mumble also binds UDP on its port, so keep it distinct from the game port.
The helper tunnels voice through TCP. Keep the Mumble UDP port closed externally.

On every PC, open Connection, enter the VPS game IP, game port and strong room
password, and leave **Use game server for voice** checked. The client derives
the Mumble login and verifies the server certificate using the game password
and game port. Click **Test voice** while a slot is free. For an
independent Mumble server use the custom option and a trusted certificate.

The relay creates fresh private room files at startup. Normal shutdown
(Ctrl+C or SIGTERM on Linux) stops its own child and removes the files.
Restart at least annually to renew the generated certificate. If Mumble
fails, the game relay stays up. Fix the issue and restart the relay for voice.

## Python relay

From the repository root, create a private `password.txt` containing a
strong room password, then start the relay with Python 3:

```sh
python3 server/relay.py --name "My Co-op Room" --port 27460 --password-file password.txt
```

Use `py` on Windows if needed. The default bind is `0.0.0.0` and the default
port is UDP 27460. Use `--bind 127.0.0.1` for same-machine testing. Run
`python3 server/relay.py --help` for the options supported by your installed
copy; older copies may lack newer flags.

To advertise online, add `--public --list-server https://rooms.example.com`
using a registry guests browse. This publishes the endpoint but does not open
a firewall or check whether game traffic reaches it. The Python relay can
also take `--public-ip YOUR_PUBLIC_IPV4` with `--public` for compatible
registries when its announcement travels over IPv6; the independent Go
registry intentionally ignores address overrides. The C# CLI does not
accept `--public-ip`.

## Connect clients

Everyone, including the story host, connects to the dedicated relay:

```ini
[Coop]
RunServer=No
Server=relay.example.com
Port=27460
Password=your-room-password
```

Use the relay's LAN address for LAN play, or `127.0.0.1` when it runs on the
game PC. Give the intended story host `PreferHost=Yes`; joining them first
avoids ambiguity. In the Windows launcher, **Connection → Test connection**
checks the UDP response and protocol, not the password. Test from the guest
network to verify reachability. Allow the UDP port in the relay's OS and VPS
firewalls; for a home relay, forward it on your router where applicable.

## Run the Python relay as a systemd service

From `server/` on the intended Linux host:

```sh
sudo ./setup-server.sh
sudo systemctl status rdr2coop-relay
sudo journalctl -u rdr2coop-relay
```

The installer manages a dedicated service user and an
`/etc/rdr2coop/password` file. Review its port, firewall and password prompts.
Use `--update` to replace the installed relay code and `--uninstall` only
when removing the service and its installed configuration. The existing
service and room agent launch the Python backend, not C#.

Passwords are used for room authentication; game UDP is not encrypted. Use a
private room and a long shared password, keep the credential file private,
and do not share raw configuration or logs that expose private information.

## Share a mock room for a guest test

Run this from the server directory on the machine that will receive UDP traffic.

```sh
python3 mock_server.py --mock-host --public --bind 0.0.0.0 --port 27460 --name SUPERTEST
```

Enter a unique room password of at least 12 characters at the prompt. Public mode
advertises your source IPv4 address, room name, UDP port, protocol and player count.
The synthetic host takes one seat. The default registry is https://192.144.12.248.
Override it with `--list-server https://example.org` or a full HTTPS URL ending in
`/v1/rooms`. Use a certificate trusted for the registry address.

Check `curl -fsS https://192.144.12.248/v1/rooms`. Guests set
`ListServer=https://192.144.12.248`, `RunServer=No` and `HostWorld=No` and
join SUPERTEST in Games. Allow inbound UDP 27460 and forward it to the mock
server if behind NAT. Use a different free port if another relay owns it.

The server sends a heartbeat every minute and attempts removal on Ctrl+C or
SIGTERM. An interrupted shutdown can leave a listing until registry expiry.
Omit `--public` to keep the mock unlisted. This is separate from WebRTC invites.
