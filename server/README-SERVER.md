# Choose and run a dedicated relay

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

## Managed voice

Use `--mumble` to run a private Mumble process with the relay. Without the flag
the relay runs alone. Install Mumble Server **1.5** on the VPS and make sure
`mumble-server --version` works under the service account. Python also needs
the `openssl` command. Run the relay as an unprivileged user. Disable any
standalone Mumble service occupying the chosen port or choose another port.

```sh
python3 server/relay.py --password-file password.txt --mumble
```

For systemd, run `sudo ./setup-server.sh --mumble` from the server directory
and keep your current password and game port when prompted. This installs the
unit and restarts the relay. Use `sudo systemctl stop rdr2coop-relay` to stop
both. Check logs with `journalctl -u rdr2coop-relay`. The update-only command
preserves the existing unit.

Allow **TCP 64738** and **UDP 27460** through the VPS and provider firewalls.
Use `--mumble-port 64739` to change the voice port, and set it on each client.
Mumble also binds UDP on its port, so keep it distinct from the game port.
The helper tunnels voice through TCP. Keep the Mumble UDP port closed externally.

On every PC, open Connection, enter the VPS game IP, game port and strong room
password, and leave **Use game server for voice** checked. The client derives
the Mumble login and verifies the server certificate using the game password
and game port. Click **Test voice connection** while a slot is free. For an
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
