# RDR2 CO-OP MODE

**Ride together. Fight together. Share the frontier.**

![Version](https://img.shields.io/badge/version-1.0.1-8b221e)
![Players](https://img.shields.io/badge/players-1--4-493429)
![Protocol](https://img.shields.io/badge/protocol-14-493429)
![License](https://img.shields.io/badge/license-GPL--3.0-blue)

An unofficial multiplayer mod for Red Dead Redemption 2 Story Mode. Host a
session with up to three friends, explore the open world and experience the
story together. Arthur Morgan remains the host; guests can choose their own
supported story characters.

[Download Windows build](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml) · [Player guide](GUIDE.md)

## Features

- **Story co-op:** host-led mission parties, shared nearby world activity, riding, combat and revives.
- **Your character, your style:** guest character presets, individual NPC wardrobes and synchronized appearances.
- **Play together:** emotes, shared satchel item transfers, money gifts, chat and party information.
- **Smooth synchronization:** default 120 Hz player and 40 Hz world update targets, with adjustable network settings.
- **Find your friends:** LAN discovery, public or password-protected rooms and customizable room registry servers.
- **Windows settings app:** host and guest profiles, key bindings, visuals and local diagnostics.

## Getting started

1. Download `RDR2-Coop-Settings.zip` from [Releases](https://github.com/Palanti-r/RDR2-COOP-MODE/releases). Development builds are available under **Artifacts** on a successful [Windows build](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml).
2. Close the game and back up your saves and existing co-op files. Extract the archive and copy `dinput8.dll`, `ScriptHookRDR2.dll`, `RDR2Coop.asi`, the complete `RDR2Coop/` folder, and `RDR2CoopCharacterPicker.exe` with its `.exe.config` into the folder containing `RDR2.exe`. Copy `scripts/RDR2Coop.ini` only if missing. See the included `README-WINDOWS.txt` for safe updates and legacy-loader precautions.
3. Check that the bundled [ScriptHookRDR2](https://www.dev-c.com/rdr2/scripthookrdr2/) supports your game version; update it if needed. The settings app requires .NET Framework 4.8. Optional playable NPC profiles require Lenny's Mod Loader (LML).
4. Open the settings EXE, configure **Host** or **Guest**, and click **Save settings**.
5. Start RDR2 in Story Mode, load a save and press **F10 twice within three seconds** to open the co-op menu. Hosts can start a room; guests can find it in **Games**.

No separate co-op setup executable is required. All players and any dedicated relay must use compatible protocol 14 builds.

## Controls

| Key | Action |
| --- | --- |
| F1 (hold) | Emote wheel |
| F2 | Co-op satchel |
| F3 | Give money |
| F4 | Toggle friend nicknames |
| F5 | Party list |
| F7 | Revive |
| F9 | Spectate while down or dead |
| F10 | Connection status; press twice for menu |
| F11 | Nemeses (when supported) |
| F12 | Scoreboard |
| Hold T | Speak to everyone in voice chat |
| U | Text chat |

Change shortcuts in the settings EXE. F6 is unassigned; gameplay location pings
have been removed. F8 is reserved for the legacy console.

## Your room registries

Open **Room registries** in the Windows settings app. Add or delete HTTP(S)
registry URLs, or select **Make primary** to choose where public hosted rooms
are announced. The Games browser searches all configured registries plus LAN.
Remove every URL for LAN-only discovery. Save settings and restart the game.
Only add registry services you trust.

## More information

[Full player guide](GUIDE.md) · [Build from source](BUILDING.md) · [Publish a Windows release](BUILDING.md#publish-a-windows-release)

This is an experimental fan project for Story Mode only, not Red Dead Online.
Use separate backup saves. Actual sync rates depend on game FPS and network
conditions; character, outfit and mission compatibility may vary.

Built on [BigCheeseThe3st/rdr2-coop](https://github.com/BigCheeseThe3st/rdr2-coop).
Distributed under [GPL-3.0](LICENSE); see [NOTICE](NOTICE) for third-party
attribution. Red Dead Redemption 2 belongs to Rockstar Games.
