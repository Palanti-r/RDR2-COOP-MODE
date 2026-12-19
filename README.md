# RDR2 CO-OP MODE

![Version](https://img.shields.io/badge/version-1.0.3-8b221e)
![Protocol](https://img.shields.io/badge/protocol-14-493429)
![License](https://img.shields.io/badge/license-GPL--3.0-blue)

An unofficial Red Dead Redemption 2 **Story Mode** co-op mod for a host and up to three friends. The host plays Arthur and leads the story. Guests play on their own saves and can select supported characters in-game. Do not use the mod in Red Dead Online.

[Stable Windows downloads](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) · [Development builds](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml) · [Player guide](GUIDE.md) · [Architecture](ARCHITECTURE.md)

## Play on Windows

1. Download `RDR2-COOP-Players.zip` from new releases (or `RDR2-COOP.zip` for Actions builds and older releases), close RDR2 and back up your Story Mode saves. Extract the whole ZIP outside the game folder. **Releases** contains published builds (older releases keep the old ZIP name); recent fixes on `master` may only be in a successful workflow's **Artifacts**.
2. **Fresh install** — Copy the **contents** of the extracted `RDR2-Coop` folder beside `RDR2.exe`. Check that `vfs.asi` is next to the game and that `lml/RDR2CoopPlayableCharacters/` contains both `metapeds.ymt` and `install.xml`. If you already use mods, back up your files and keep existing working loaders, settings and custom profiles. Check ScriptHook compatibility before starting RDR2.
3. **Updating** — Close RDR2 and save launcher settings. In `RDR2-COOP.exe`, choose **Check for updates** for stable releases or **Update from master** for the [latest tested development ZIP](https://github.com/Palanti-r/RDR2-COOP-MODE/releases/download/master-build/RDR2-COOP.zip). If your launcher has no updater, use the new ZIP. [Release notes](https://github.com/Palanti-r/RDR2-COOP-MODE/releases/tag/v1.0.3) · [Update guide](GUIDE.md#launcher-updates)
4. For a private game use **Play together** below. For an existing server or traditional hosting, open the installed settings app. Choose **Connection → Host** or **Guest**, then **Save settings**. Launch Story Mode, load a save and press **F10 twice within three seconds**. Hosts choose **Host here**; guests can find rooms in **Games**. Use compatible protocol 14 builds on every player and relay, ideally the same ZIP on both PCs.

A LAN group can use the built-in relay. For guests outside the LAN, the host or dedicated relay must be reachable over **UDP 27460** by default. A public room listing advertises the endpoint; it does not open the port. [Connection and relay guide](GUIDE.md#dedicated-and-mock-servers)

## Play together with friends

Use the same build on all PCs. Open **RDR2-COOP.exe** beside the game before launching RDR2. Click the globe to change language.

1. **Host** — Choose **Play together → Create room → Copy invite**. Send it privately to up to three friends.
2. **Friends** — Copy the entire invitation, then click **Paste invite and join**.
3. When **Connected** appears, keep the launcher open. Have the host load Story Mode first, then friends can load their saves. Closing the host launcher ends the room. To switch rooms, close the game first.

**If asked for a reply**, one friend at a time clicks **Copy reply** and sends it to the host. The host copies it, selects **Have a reply?** if shown, clicks **Paste reply**, then **Copy reply** and sends the result back. The friend copies that message and clicks **Paste reply** within two minutes. This step is required until the [matching service](list-server/README.md) is deployed.

Only share invitations with trusted friends. They grant access to the private room and direct connections reveal addresses to peers. No personal VPS or port setup is needed on supported networks. Some networks block direct connections. Try another host or a dedicated server if pairing fails. The globe changes the friends screen, navigation and common launcher controls. Advanced settings, diagnostics and the game can still display English.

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

## More information

[Windows settings app](tools/CharacterPicker/README.md) · [Build and test](BUILDING.md) · [Contributing](CONTRIBUTING.md) · [Dedicated relays](server/README-SERVER.md) · [Go room registry](room-registry/README.md)

Based on [BigCheeseThe3st/rdr2-coop](https://github.com/BigCheeseThe3st/rdr2-coop). Distributed under [GPL-3.0](LICENSE); see [NOTICE](NOTICE) for third-party attribution.
