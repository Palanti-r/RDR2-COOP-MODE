# RDR2 Co-op — Story Mode (Palanti-r fork)

![Version](https://img.shields.io/badge/version-1.0.0-8b221e)
![Protocol](https://img.shields.io/badge/protocol-14-493429)
![License](https://img.shields.io/badge/license-GPL--3.0-blue)

An unofficial Red Dead Redemption 2 Story Mode co-op mod for a host and up to
three friends. Ride, fight, explore, join mission parties, revive teammates and
play games together. The host leads the shared story; players load their own
saves. This is not a Red Dead Online mod.

This repository is a fork of [BigCheeseThe3st/rdr2-coop](https://github.com/BigCheeseThe3st/rdr2-coop),
with additional gameplay features, developer tools and a redesigned Windows settings
application. **Version: 1.0.0 (protocol 14).**
The first major fork release is built and tested by GitHub Actions.
Use matching fork builds on all players and a compatible relay. Protocol 14 deliberately rejects protocol 13 clients and relays; update all peers and dedicated/mock servers together. The packet layout is unchanged.

[Windows builds](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml) ·
[Fork releases](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) ·
[Issues](https://github.com/Palanti-r/rdr2-coop/issues)

## Features

| Feature | Description |
| --- | --- |
| Story co-op | Up to four players, host mission parties, shared nearby world activity, riding, combat and revives. |
| Guest characters | Choose story character presets in the in-game Character tab; safe runtime guest model switching. |
| Emote wheel | Eight native gestures, dark separated radial textures, original game icons and red selection; keyboard, mouse and controller input. |
| Item sharing | Co-op satchel with native Use item requests and transfers of supported consumables and ammo within 2 m, quantity selection and recipient confirmation. |
| Friend nicknames | Nickname-only highlights through obstacles, adjustable range and a live F4 toggle. |
| Host mission HUD | Guests receive the host's current mission and cached objective text when available. |
| Diagnostics | In-game Debug Logging with relay ping, recent network events and local export; Windows essential installation checks and local network logs; no automatic diagnostic uploads. |
| Games and communication | Chat, money gifts, poker, other table games and contests. |
| Local test tools | Python mock relay with a stationary synthetic player and mock-host mode; restricted local God Mode / Debug controls, including **F10 > Session > Native Trainer / God Mode** (no dedicated hotkey). |

These are features present in the source. In-game compatibility is still experimental: mission
coverage, native inventory actions, visual rendering and model changes depend on
the game state and loader. Use separate test saves; do not assume every mission
or character is compatible. Individual changes and their validation status are
listed with each pull request.

## Download and install

### Windows — fork settings package

1. Download **RDR2-Coop-Settings.zip** under **Artifacts** on a successful
   [Windows build](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml).
   If a package is unavailable, use the local build instructions below.
2. Close the game, extract the archive and open its `RDR2-Coop/` directory.
   Copy `RDR2Coop.asi`, the complete `RDR2Coop/` runtime folder,
   `RDR2CoopCharacterPicker.exe` and its `.exe.config` beside `RDR2.exe`.
   Copy `scripts/RDR2Coop.ini` only if missing; back up existing settings and
   runtime (including its save backups) before updating. See the included
   `README-WINDOWS.txt` for legacy-loader precautions.
3. For a fresh install, copy the included `dinput8.dll` and `ScriptHookRDR2.dll`
   from the same directory beside `RDR2.exe`. Keep a newer working ScriptHook installation when updating.
4. Open `RDR2CoopCharacterPicker.exe` in the game folder (requires .NET Framework 4.8).
   For playable NPCs, choose **Install character mods** to install the built-in guest profiles. If prompted for Lenny’s Mod Loader, select its Beta 11 ZIP or unpacked folder.
   Configure Host or Guest, save settings and restart the game.
5. Start RDR2 in Story Mode and load a save. Press **F10 twice within three
   seconds** to open the co-op menu.

The package builder uses a checksum-pinned upstream Windows package and
rebuilds the fork's two mod DLLs and settings EXE. The standard loader uses
the bundled .NET 9 runtime; the legacy ScriptHookRDR2DotNet V2 loader requires
.NET Framework 4.8. Keep only one co-op loader active. ScriptHookRDR2 is required.

See the [Windows settings guide](tools/CharacterPicker/README.md) and
[manual installation/build instructions](BUILDING.md). Back up your game saves,
INI and installed DLLs before upgrading. The in-game updater still targets the
original upstream releases: set `UpdateCheck=No` under `[Coop]` if you want to
stay on this fork and update manually. Do not select upstream version switches
if you intend to keep the fork's features.

### Linux (Steam + Proton)

The original project provides a Full ZIP and a Python installer. Run
`python3 setup.py` from the extracted upstream Full ZIP to configure the game;
`python3 setup.py --uninstall` removes the installation. Set Steam launch options:

```text
WINEDLLOVERRIDES="dinput8=n,b" %command%
```

To install the fork's rebuilt mod on that setup, use the matching loader and
[build/install instructions](BUILDING.md). The Windows settings utility is a
.NET Framework desktop application; edit the INI manually on other systems.
The legacy enRage integration needs the additional .NET 4.8 setup and compatible
upstream patch. The enRage patch is unofficial and not supported by its author.

Original releases and installers are available from the
[upstream releases](https://github.com/BigCheeseThe3st/rdr2-coop/releases)
and [upstream Nexus page](https://www.nexusmods.com/reddeadredemption2/mods/11238).
They are not necessarily equivalent to the fork's current source version.

## Start a co-op session

In the Windows settings application, choose **Connection**.

| Role | Settings |
| --- | --- |
| Host | Player name, room name, UDP port (default 27460), room password. Enable UPnP or public room listing only if needed. |
| Guest | Player name, host address or room name, port and room password. Leave the address blank to join via the in-game menu. |

Save settings and restart RDR2. Guests should be past Chapter 1 (the snowy
mountain map is otherwise restricted). The host can be in Chapter 1 and use
mission parties to bring friends along. The host leads the story; a guest
character swap uses safe free-roam checks and is not a new independent story
progression system.

### Example: private LAN room

On the host, set the following existing keys in `scripts/RDR2Coop.ini`:

```ini
[Coop]
RunServer=Yes
Port=27460
Password=replace-with-a-private-password
Public=No
PreferHost=Yes
UpdateCheck=No
```

On each guest, use:

```ini
[Coop]
RunServer=No
Server=192.168.1.10
Port=27460
Password=replace-with-a-private-password
PreferHost=No
UpdateCheck=No
```

Replace the example address with the actual host's LAN IP and choose your own
password. Merge settings into existing sections rather than duplicating them.
Keep the INI private because it can contain room passwords.

## In-game co-op menu

Open with **F10 twice** (default), or configure `[Keys] ServerBrowser`.
The Session tab always shows the current relay ping at the bottom right; `Ping: N/A` means the link is disconnected or no measurement is available yet.

| Tab | Available actions |
| --- | --- |
| Session | Join/host rooms, mission party, emote wheel, satchel, money gifts and other session actions. |
| Games | Table games and contests. |
| More | Debug Logging, version/update options and existing diagnostic settings when available. |
| Visuals | Friend nicknames, through-walls visibility, highlight range, native RDR2 fonts and host mission HUD. |
| Character | Select a supported guest character or restore the original story character. |

Use **Q/E**, Left/Right or Tab to change tabs, Up/Down to select a row,
Enter to activate it, and Esc to close/go back. Options depend on the session
and current gameplay state.

### Password-protected rooms

The co-op room list shows a padlock next to rooms that report password protection.
The details panel distinguishes protected rooms, explicitly open rooms and
older servers that do not report password status. The icon is informational;
joining and password entry are unchanged. LAN discovery uses an optional
one-byte suffix; online icons require a compatible room-list service and an
updated host announcement. No passwords or password hashes are advertised.

### Default shortcuts

| Key | Action |
| --- | --- |
| F1 | Hold for emote wheel; release to play. |
| F2 | Open co-op satchel (use or transfer items). |
| F3 | Open money transfer selector. |
| F4 | Toggle friend nicknames. |
| F5 | Toggle party list. |
| F6 | Unassigned. |
| F7 | Look for the red badge with an ivory cross. Stand within 2.5 m of the downed partner and press once to help them up. |
| F8 | Reserved for legacy ScriptHook console. |
| F9 | Spectate a partner while down or dead (when enabled). |
| F10 | Show co-op status; press twice to open the menu. |
| F11 | Guest enRage nemeses (when supported). |
| F12 | Toggle session scoreboard. |
| Hold T | Speak to everyone in the room. Release to mute. |
| U | Open text chat. |

Change keys in the Windows app or the INI. Set a shortcut to `None` to disable it; blank newly defaulted shortcuts use the default. Existing nonempty custom bindings are preserved. F12 may take a Steam screenshot; rebind it if necessary. Gameplay location pings have been removed; relay latency remains visible.

### Network synchronization defaults

The maximum-quality profile is the default for new installations and missing
network settings:

```ini
[Net]
SendHz=120
WorldHz=40
SmoothingMs=35
RetaskMs=75
VehicleMode=glide
```

These are the highest supported player and world rate settings, not guaranteed
measured update rates: sending is driven by the game tick, with fractional pacing and no catch-up bursts. At 60 FPS player snapshots cannot exceed 60 Hz. For lower CPU load
or unstable connections, try 40/20 Hz, 70 ms smoothing and 150 ms retask.
Existing explicit INI values are respected; update them in the Windows settings
app or active INI and restart the mod. This profile needs in-game validation.

### Room registries

In the Windows settings app, open **Room registries** to add or delete base URLs.
The browser searches every configured registry plus LAN, and combines duplicate
endpoints. The first registry is used when announcing a public hosted room.
Use **Make primary** to change it. Delete all URLs for LAN-only discovery.
Save settings and restart the game. Only add registry services you trust.

## Gameplay guide

### Character selection

Select your guest character using **F10 → Character** in Story Mode. The in-game selector writes `RDR2Coop.character` next to the active INI; the Windows settings app leaves the selection unchanged. Actual switching requires a connected guest on foot in safe free roam. The host remains Arthur Morgan.

### Clothing and cutscenes (experimental)

Open **F10 twice → Character → [character name]** for that character's own page.
Choose **Select [name]** to request the character, or **Clothes / cycle outfits**
in safe guest free roam. Q/E or Left/Right cycle only that model's native
outfit presets on a local stand-in. Up/Down turn it. Esc returns to that
character's page, and Esc again returns to the Character list. When you are
playing as the same selected NPC, Enter wears the displayed outfit, returns
to the character page, and co-op shares the appearance with your partners.
Other characters' clothes are preview-only until you are playing as them.
Epilogue John can be previewed here and wears clothes through his story wardrobe.
On your current guest's page, choose **Raise bandana** to cover your face or
**Lower bandana** to wear it around your neck. Stand on foot in free roam.
This cosmetic change can replace neckwear. Allow a few seconds for teammates
to see it. Changing outfits can replace the bandana. Arthur uses the story controls.

Baths, haircuts and missions pause outfit changes. Some NPC models have limited
support for protagonist clothing and story animations.

The Character tab and individual character pages offer 22 profiled NPC guests and epilogue John.
The picker checks whether the running game has each model. Micah Bell has stock
NPC settings. Reverend Swanson is excluded after a reported gameplay failure.
Older selections of either character fall back to Charles Smith.

On a guest's synchronized cutscene replay the mod attempts to clone the selected
character with their current appearance. If the scene already has that model
in its cast, the clone takes that role; otherwise it takes the host's lead
role on that guest's screen only. Arthur remains the host's actual story
protagonist. The original cast remains the fallback if the clone is unavailable.
Not every scene exposes a usable role, and model-specific animations, facial
performance and native wardrobe compatibility need in-game testing.

### Emotes

Hold **F1** or open **F10 → Session → Emote wheel**. Choose Wave, Tip your hat, Point, Come
here, Clap, Laugh, Yes or No with mouse, arrows or the controller. Confirm
with Enter/click (or the controller's confirm control). A configured hold
shortcut selects an emote on release. Emotes are synchronized with partners.

### Satchel: use or transfer items

Open **F10 → Session → Satchel** in safe free roam on foot. The new co-op
overlay uses RDR2's native inventory item textures, a five-column grid,
quantity badges, All / Provisions / Tonics / Ammo categories and item details.
The category strip sits at the top right, matching the Session menu, with
Q/E key caps and a red underline on the active category. Use Q/E to change
category, arrows to select, Enter to confirm and Esc to go back. Controller navigation uses LB/RB, D-pad, A and B. An optional direct
shortcut is F2 by default (`[Keys] CoopSatchel=F2`).

For ammo, both players need the updated mod. Open **F2 → Ammo**, select an
owned type and choose **Transfer to partner**. Each unit is one round or
arrow. The game tracks each variant separately. If your partner can only
take part of the offer, the receipt returns the balance to you.

For a consumable, choose **Use item (1)** or
**Transfer to partner**. Transfer is available when a teammate is within
**2 metres**. Choose the recipient, quantity (1–5) and review the offer before
sending it. The recipient reviews and accepts or declines it under
**Session → Accept item gift**, using the same illustrated interface.
Item actions are revalidated before sending; nothing is debited until
acceptance. This is a separate native-styled co-op overlay, not an injection
into the original Rockstar satchel.

Both clients recheck proximity before inventory mutation. Native consumption
and actual inventory changes are experimental. The transfer list excludes weapons and quest
items. If the connection drops after debit, check both
inventories and logs before retrying; an uncertain transfer is not
automatically refunded. Use disposable saves for testing. This is the co-op
satchel menu, not a modification of Rockstar's original inventory UI.

### Give money to a partner

Press **F3** or open **F10 → Session → Give money to a partner** in safe free roam on foot.
The cash interface opens as a submenu of the existing F10 Session menu,
using its original frame and navigation rather than the separate satchel
overlay. It shows your balance, session partners and a two-sided amount selector. Left/Right (or D-pad Left/Right) decrease or
increase by $1, starting at $1. The maximum is your whole-dollar available
balance, capped at $10,000. Fractional cash remains in your wallet.
Enter/A opens the final review; Esc/B goes back. Change amount returns to
the selector with the previous amount. Confirm before debiting. Esc/B
from partner selection returns to Session; a completed send returns there too.

Each transfer is capped at $10,000 and your available cash. Only one outgoing
gift is pending at a time. Unlike item transfers, money gifts do not require
a two-metre distance or recipient acceptance: the existing protocol credits
an available recipient automatically and acknowledges delivery. The original
10-second automatic refund behaviour remains, including its limitation:
if every acknowledgement is lost after credit, both sides may retain the
money. This UI change does not solve that protocol ambiguity.

### Visuals and mission objectives

Use **F10 → Visuals** for live controls, or edit the corresponding INI keys:

```ini
[Visuals]
Names=Yes
NamesThroughWalls=Yes
NameRange=150
GameFont=True
MissionTasks=Yes

[Keys]
NameHighlight=F4
```

Through-wall highlights display only teammate nicknames, not bodies or NPC
outlines. The default range is 150 m, with 50/100/150/200/300 m presets in the
menu. The guest mission HUD shows the host's cached objective when the game
exposes it; some missions do not populate the cache. Stale or completed
mission snapshots are hidden/cleared. The guest display does not control
the host's mission scripts.

## Windows settings app

The launcher retains Connection, Visuals, God Mode / Debug, Diagnostics, Network and additional configuration pages. Character selection is handled in-game; clothing is left to the original game. Keep the EXE and its .config file together.

See the [settings app guide](tools/CharacterPicker/README.md) for connection profiles and diagnostics.

## Dedicated and mock servers

For an independent online room list for this fork, see the [Go room registry](room-registry/README.md). It implements the existing discovery API and can be deployed on your own VPS without changing the UDP relay.

### Dedicated relay

The built-in game relay uses UDP 27460 by default. For an always-on server,
run the dependency-free Python 3 relay on Windows, macOS or Linux:

```sh
cd server
python3 relay.py --password YOUR-PASSWORD
```

Use `py` instead of `python3` on Windows if needed. Set `RunServer=No` and
the relay address/port in each client's INI. Forward UDP 27460 if outside
your LAN; use a strong private room password. See the
[server guide](server/README-SERVER.md) for further options and service setup.
Room discovery uses local broadcasts and the configured online list service.

### Local solo testing

Run the mock relay on the game PC:

```sh
cd server
python3 mock_server.py
# Or reserve the host seat to test as a real guest:
python3 mock_server.py --mock-host
```

It listens on 127.0.0.1:27460 by default, password `mock-test`, and spawns
the synthetic player MockStatic (Charles Smith by default). For mock-host
testing, use:

```ini
[Coop]
Server=127.0.0.1
Port=27460
Password=mock-test
RunServer=No
PreferHost=No
Public=No

[Gameplay]
HostWorld=No
```

The mock-host mode reserves the host seat so the real game joins as a guest.
It simulates player state, not a full story, mission or NPC world. The launcher
**God Mode / Debug** page can request local invincibility, healing and model
selection. Invincibility/healing are restricted to eligible external loopback
test sessions and safe game states, not ordinary multiplayer rooms. Use
`python3 mock_server.py --help` for model/distance/rate options.

## Troubleshooting

### Character invisibility, bathing and haircuts

For NPC guests, use **Character → [character name] → Clothes / cycle outfits** to preview and wear a model-specific outfit in free roam. Automatic recovery only detects
persistently empty components; partial or incompatible nonempty outfits may
still need manual recovery. John uses the native protagonist system and his
bath compatibility on a switched Arthur save remains under investigation.

Before reproducing, select **F10 → Character → Appearance diagnostics (60 seconds)**.
Attempt to change clothes, take a bath or visit a barber, then export
**More → Debug Logging**.
The local report records actual/desired/story model hashes, clothing type
(read-only when the known globals are verified), component count, camera,
control, bath start/end and barber-shop/seat state. No story clothing globals
are modified by this diagnostic. Model and outfit changes wait through native
bathing or grooming and a three-second settling interval; empty looks and
transitional looks are not broadcast. The barber guard uses the running native
shop script, nearby barber seat and camera/control state; its detection must
be verified in-game. Native haircut compatibility for a switched John or an
NPC remains experimental. NPC hair is part of the model's outfit assets;
there is no independent NPC hairstyle selector in this build.

In game, open **F10 → More → Debug Logging** to see connection status, host/guest
role, relay ping (when available) and recent network events. Scroll with
Up/Down; press Enter on the debug screen to save a report beside the game,
named `RDR2Coop.Debug_<timestamp>.log`. The Windows app's Diagnostics page
can check installed files and copy/export network logs.

Logs in the game's `scripts/` folder:

| File | Purpose |
| --- | --- |
| RDR2Coop.log | Mod events and errors. |
| RDR2Coop.Host.log | Native loader. |
| RDR2Coop.Core.log | Script host. |
| RDR2Coop.Network.log | Local connection diagnostics. |

For more connection detail, set `[Testing] NetworkDebug=Yes` and restart.
If the menu does not open, enable `DebugMode=Yes` under `[Testing]` to record
menu input. Inspect logs before sharing and never include passwords or private
connection settings. Report fork-specific issues at
[GitHub Issues](https://github.com/Palanti-r/rdr2-coop/issues).

## Build from source

Requirements for the Windows package: Git, Python 3 and the .NET 9 SDK.

```sh
git clone https://github.com/Palanti-r/rdr2-coop.git
cd rdr2-coop
python3 tools/CharacterPicker/build-package.py
```

The output is `dist/RDR2-Coop-Settings.zip`. For individual DLLs, the full
Linux build, loader prerequisites and installation paths, see
[BUILDING.md](BUILDING.md). The legacy build uses the ScriptHookRDR2DotNet V2
2.2.0 API; the standard loader uses the port under `api/`.

Automated tests:

```sh
dotnet run --project tests/NetTests.csproj -c Release
cd server
python3 -m unittest -v test_mock_server
```

Builds and tests do not replace in-game validation. See
[VERSION](VERSION) and the [releases](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) for release history.

## Credits and license

Original RDR2 Co-op: [BigCheeseThe3st](https://github.com/BigCheeseThe3st/rdr2-coop).
See the original project's [Nexus page](https://www.nexusmods.com/reddeadredemption2/mods/11238)
and [Discord](https://discord.gg/NAYzjAaQDs) for upstream information. The original
project's optional [support page](https://ko-fi.com/rdr2_coop) describes its
wildlife conservation initiative; it is not a support page for this fork.

Source code: GPL-3.0 — see [LICENSE](LICENSE) and [NOTICE](NOTICE) for third-party
notices. Red Dead Redemption 2 and its artwork belong to their respective
owners. This unofficial fork is not affiliated with Rockstar Games.
