# RDR2 CO-OP MODE

![Version](https://img.shields.io/badge/version-1.0.5-8b221e)
![Protocol](https://img.shields.io/badge/protocol-14-493429)
![License](https://img.shields.io/badge/license-GPL--3.0-blue)

An unofficial Red Dead Redemption 2 **Story Mode** co-op mod for a host and up to three friends. The host plays Arthur and leads the story. Guests play on their own saves and can select supported characters in-game. Do not use the mod in Red Dead Online.

[Stable Windows downloads](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) · [Development builds](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml) · [Player guide](GUIDE.md) · [Architecture](ARCHITECTURE.md)

## What's new in v1.0.5

- The donation panel shows the selected USDT network and read-only address below the QR code. The buttons have softer corners and a short color fade. Selection and copying take effect immediately.
- Riders, horses and wagons skip intermediate positions during large jumps. NPCs stop steering with stale velocity after prediction expires. The game still uses protocol 14.
- The [optional XML content pack](tools/CharacterPicker/README.md#experimental-story-mode-content-pack) is available for personal builds only. The standard download includes the guest profiles and LML.

## Play on Windows

1. Close RDR2 and back up your Story Mode saves, settings and mods. [Download the v1.0.5 player ZIP](https://github.com/Palanti-r/RDR2-COOP-MODE/releases/download/v1.0.5/RDR2-COOP-Players.zip) and extract it outside the game folder.
2. Copy **everything inside the extracted RDR2-Coop folder** beside **RDR2.exe**. Keep your custom settings and profiles. Check that `dinput8.dll`, `ScriptHookRDR2.dll` and `vfs.asi` sit beside the game and that `lml/RDR2CoopPlayableCharacters/` contains `metapeds.ymt` and `install.xml`.
3. Open **RDR2-COOP.exe**. For an existing installation, use **Check for updates** for stable releases. **Update from master** installs the latest tested development build. [Release notes](https://github.com/Palanti-r/RDR2-COOP-MODE/releases/tag/v1.0.5) · [Update guide](GUIDE.md#launcher-updates)

## Play with friends over the internet

Everyone should use the same release. Save your player name under **Direct IP**, then open **Connection → Online Co-op**. You can try this without hosting a VPS or forwarding ports.

1. **Host** — Select **Create room**, then use **Copy invite** and send the code privately to your friends. For a public room, select **List my room publicly** before creating it. Share any password separately.
2. **Guest** — Paste the invite or select a room under **Browse rooms**. Enter the password if required and click **Join room**.
3. **Host** — For a public room, verify the guest’s request tag and choose **Approve**. Hosts can also kick guests or ban them for the session.
4. Once both launchers show **Connected**, start Story Mode and load a save. Keep the launcher open. Exiting the host’s game closes the room.

Direct connections can reveal your IP address to other players. **Relay only** requires a working TURN service. If the launcher asks for host moderation support, the listener operator should update the [room listener](https://github.com/Palanti-r/rdr2-roomlistner) and check that the WebSocket handshake passes `X-Coop-Routes: 1`. For other failures, use **Copy details** and review the report before sharing. [Online Co-op guide](GUIDE.md#online-co-op)

For **Direct IP** play, select Host or Guest, save settings and open Story Mode. Press **F10 twice within three seconds** to open the session menu. Internet guests need a reachable host or relay on UDP 27460 by default. [Connection and relay guide](GUIDE.md#dedicated-and-mock-servers)

## Host from the launcher

Choose **Connection → Local server — launcher**, set the room password and UDP port, then click **Save and start** before launching Story Mode. Leave the launcher open. RDR2 joins on loopback and the launcher handles the relay, optional managed voice, UPnP and public listing. The green dot checks local UDP replies every three seconds. **Stop server** or closing the launcher disconnects everyone. Choose **Host — in game** to return to hosting inside RDR2.

**Get public IP** contacts api.ipify.org only when clicked. **Copy address** copies the IPv4 address and game port. Share the password separately. Friends enter the address and port in separate Guest fields. For internet play allow UDP 27460 and, for managed voice, TCP 64738 by default. Local status cannot confirm external access. Have a friend test from another network, especially behind carrier-grade NAT.

## Manage a Linux VPS from Windows

1. Install the relay on the VPS with [the server setup script](server/setup-server.sh). This panel controls the existing `rdr2coop-relay.service` systemd unit. It does not install software or change firewall rules.
2. Open **VPS server**. Enter the VPS IPv4 address or hostname, SSH port (usually 22) and Linux username. **Save SSH settings** remembers these fields and the authentication method for this Windows user.
3. Choose **SSH key / agent** for a default OpenSSH key or a key loaded in your agent, or **Password** if your server allows it. Use a current Windows OpenSSH Client. The launcher skips SSH config files and opens a console per action. Verify the server fingerprint independently before accepting a new host key. Type any password or passphrase in OpenSSH only.
4. **Check status** reads the service state. **Start**, **Stop** and **Restart** require confirmation and root or sudo permission. The timestamp shows the last check. SSH failures leave service status unknown. If the relay manages Mumble, stopping it also stops managed voice.
5. **Use for game** copies only the VPS address. Enter the game UDP port and room password separately, then **Save settings**. Use **Test connection** to check UDP reachability. SSH status alone cannot tell whether players can reach the game.

### Control voice hosting

In **VPS server**, select your voice service and click **Check voice**. Use **Start voice** or **Stop voice** for standalone Mumble and **Enable voice** or **Disable voice** for managed voice. Confirm the VPS and action.

- **Standalone Mumble** starts or stops `mumble-server.service` immediately. It leaves boot settings and the game relay alone. Use the separate Mumble connection settings and a trusted certificate for this service.
- **Relay-managed Mumble** controls voice at relay startup. On existing installations, first run `sudo ./setup-server.sh --update` from the updated server directory. This restarts the relay. Applying managed changes restarts an active relay and disconnects players. A stopped relay stays stopped. Stop standalone Mumble first and ensure it will not reclaim the port at boot. Use **Use game server for voice** and **Test voice** to check login.

For **Local server — launcher**, use **Start Mumble when hosting on this PC** in Connection before starting. The **Test connection** and **Test voice** buttons use the Connection fields from any tab. **Diagnostics** checks files and saved settings and can export a report. Review the report for local paths and log details before sharing.

## Voice chat

Hold **T** to speak to everyone in the room, regardless of distance. Open **Session → Voice chat** in game to leave or rejoin.

In **RDR2-COOP.exe → Connection → Voice chat**, choose where to connect.

- **Game host or managed VPS** — Leave **Use game server for voice** checked. Enter the game server IP or hostname, game port and room password. If you host from your PC, leave **Start Mumble when hosting on this PC** checked and start the room in Story Mode.
- **Separate Mumble server** — Clear **Use game server for voice** and enter the custom IP or hostname, voice port and voice password. The address must match a trusted TLS certificate.

With the server running and a slot free, click **Test voice**. It briefly signs in without opening your microphone. Save settings and restart RDR2.

### Run voice on a VPS

Install Mumble Server 1.5 on the server and make sure `mumble-server` is on PATH. The Python relay also needs OpenSSL. From the repository root, use a private file containing your room password and run the relay as an unprivileged user.

```sh
python3 server/relay.py --password-file password.txt --mumble
```

Allow **UDP 27460** for gameplay and **TCP 64738** for voice through both the VPS and provider firewalls. To change the voice port, add `--mumble-port 64739` and set the same voice port on every PC. Stopping the relay with Ctrl+C or SIGTERM on Linux also stops the Mumble process it started.

See the [Linux service instructions](server/README-SERVER.md#managed-voice) or the [C# relay instructions](server-csharp/README.md#managed-voice).

## What the mod shares

- **Story:** host-led mission parties and supported nearby world activity. Guests can see the host's cached objective text when the game exposes it; this does not synchronize every mission prompt, script or cutscene.
- **Map:** teammate, shared waypoint and supported activity / mission markers. Distant co-op markers can appear on the radar edge. The game still controls its own icons.
- **Movement:** the current development build targets 60 player updates and 20 world updates per second, with a 50 ms starting smoothing delay. It also improves recovery from late packets and how partners' climbing and mounted aim are shown. Existing INI values are preserved on upgrade. Native poses are best-effort.
- **Play together:** riding, revives, chat, emotes, supported item and ammo transfers, money gifts and table games. Guest outfits and native interactions depend on the selected model and game state.

| Key | Default action |
| --- | --- |
| F1 (hold) | Emote wheel |
| F2 / F3 | Co-op satchel / give money |
| F4 / F5 | Friend nicknames / party list |
| F7 | Revive |
| F9 | Spectate while down or dead (when enabled) |
| F10 | Connection status; twice for the menu |
| F11 / F12 | Nemeses (when supported) / scoreboard |
| U | Text chat |
| Hold T | Push-to-talk voice |

F6 is unassigned; gameplay location pings were removed. F8 is reserved for the legacy console. Change key bindings in the settings app.

## Optional donations

Choose **TRON (TRC20)**, **Arbitrum One**, **TON** or **Ethereum** below the QR code. Scan it or use **Copy address**. In your wallet, select **USDT** and the same network, then verify the address before sending. Arbitrum and Ethereum share an address, so the QR code alone cannot distinguish them. Donations are optional and the launcher never initiates a transfer.

## More information

[Windows settings app](tools/CharacterPicker/README.md) · [Build and test](BUILDING.md) · [Contributing](CONTRIBUTING.md) · [Dedicated relays](server/README-SERVER.md) · [Go room registry](room-registry/README.md)

Based on [BigCheeseThe3st/rdr2-coop](https://github.com/BigCheeseThe3st/rdr2-coop). Distributed under [GPL-3.0](LICENSE); see [NOTICE](NOTICE) for third-party attribution.
