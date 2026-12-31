# RDR2 Co-op — Story Mode (Palanti-r fork)

![Protocol](https://img.shields.io/badge/protocol-14-493429)
![License](https://img.shields.io/badge/license-GPL--3.0-blue)

An unofficial Story Mode co-op mod for a host and up to three friends, based on [BigCheeseThe3st/rdr2-coop](https://github.com/BigCheeseThe3st/rdr2-coop). Each player loads their own save. The host leads the story. Use separate backup saves and do not load this mod in Red Dead Online.

This guide describes the fork's current development branch. [Releases](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) contains published versions; recent merged fixes may only be in an Actions artifact. Use the same build on all players when testing and a protocol 14 relay. Protocol 13 clients and relays are incompatible.

[Windows builds](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml) ·
[Fork releases](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) ·
[Issues](https://github.com/Palanti-r/RDR2-COOP-MODE/issues)

## Features

| Feature | Description |
| --- | --- |
| Story co-op | Up to four players, host mission parties, shared nearby world activity, riding, combat and revives. |
| Guest characters | Choose story character presets in the in-game Character tab; safe runtime guest model switching. |
| Emote wheel | Eight native gestures, dark separated radial textures, original game icons and red selection; keyboard, mouse and controller input. |
| Item sharing | Co-op satchel with native Use item requests and transfers of supported consumables and ammo within 2 m, quantity selection and recipient confirmation. |
| Friend nicknames | Nickname-only highlights through obstacles, adjustable range and a live F4 toggle. |
| Host mission HUD | Guests see the host's cached objective text when available, even outside the mission party. |
| Map and radar | Distant teammate and other shared co-op markers can be visible on the radar edge. |
| Remote movement | The development build smooths irregular packet arrivals and improves climb and mounted aim playback. |
| Diagnostics | In-game Network log with relay ping, recent network events and local export; Windows essential installation checks and local network logs; no automatic diagnostic uploads. |
| Games and communication | Chat, money gifts, poker, other table games and contests. |
| Local test tools | Python mock relay with a stationary synthetic player and mock-host mode. |

These are features present in the source. In-game compatibility is still experimental: mission
coverage, native inventory actions, visual rendering and model changes depend on
the game state and loader. Use separate test saves; do not assume every mission
or character is compatible. Individual changes and their validation status are
listed with each pull request.

## Download and install

### Windows fork package

Download `RDR2-COOP-Players.zip` from new releases or `RDR2-COOP.zip` from older [Releases](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) or the **Artifacts** section of a successful [Windows build](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml). Use the same artifact on both PCs when testing a new fix.

1. Close RDR2, back up your saves and existing settings, and extract the complete ZIP outside the game.
2. **Fresh install** — Copy the **contents** of the extracted `RDR2-Coop` folder beside `RDR2.exe`. Check that `vfs.asi` is next to the game and that `lml/RDR2CoopPlayableCharacters/` contains both `metapeds.ymt` and `install.xml`. If you already use mods, back up your files and keep existing working loaders, settings and custom profiles. Check ScriptHook compatibility before starting RDR2.
3. **Update or manual install:** use the bundled `README-WINDOWS.txt`. Preserve the active INI, `RDR2Coop.character`, the runtime's `backup/` subfolder and any newer working ScriptHook files. Do not install the legacy and standard co-op loaders together.
4. Open the installed app, configure Host or Guest and save. The ZIP includes Lenny’s Mod Loader (LML) Beta 11 and the guest profiles. Use the **Character** tab *in the game* to choose a model.
5. Start RDR2 in Story Mode, load a save and press **F10 twice within three seconds**.

The standard loader uses the bundled .NET 9 runtime. The settings app and alternative legacy ScriptHookRDR2DotNet V2 loader require .NET Framework 4.8. The in-game updater points to upstream releases; keep fork-specific features by setting `[Coop] UpdateCheck=No` and using the Windows launcher for updates. The [settings app guide](tools/CharacterPicker/README.md) explains install, repair, uninstall and connection tests.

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

## Launcher updates

**Update from master** downloads the latest tested Windows development build from GitHub. It works even when the version number has not changed. Check the commit shown before confirming. To get the button for the first time, download [the master ZIP](https://github.com/Palanti-r/RDR2-COOP-MODE/releases/download/master-build/RDR2-COOP.zip), extract it outside the game and run its launcher. Stop any local relay first. The update checks the ZIP against the SHA-256 for the selected commit. If publication is in progress, retry in a few minutes.

**Check for updates** follows stable releases. Repairing from stable can replace development changes when both builds use the same version number.

New launchers prefer `RDR2-COOP-Players.zip` and check its SHA-256 before replacing files. The launcher runs without a separate `.exe.config` file. Older updaters still download `RDR2-COOP.zip`, a compatibility copy with the .NET startup file they require. When upgrading from v1.0.2, reopen the updated launcher and check for updates again to restore any missing LML files and guest profiles. Existing settings remain in `scripts/RDR2Coop.ini`.

1. Close RDR2 and save pending settings. Open **RDR2-COOP.exe → Check for updates**. If your old launcher lacks the button, [download the latest ZIP](https://github.com/Palanti-r/RDR2-COOP-MODE/releases/latest/download/RDR2-COOP.zip), extract it outside the game and use the new launcher.
2. Confirm the game folder. The launcher checks the latest stable GitHub release. When the version matches, you can still repair missing or changed files. Cancel to skip the download.
3. The launcher downloads the complete ZIP and checks it against the release's SHA-256 checksum. It closes so the Windows worker can replace the launcher itself. Wait for the result before reopening the game.
4. Only changed or missing standard co-op files are installed. Previous copies are kept in `RDR2Coop/backup/update-*/previous`. If a write fails, the worker attempts to restore them. If recovery is incomplete, use the backup path in the error message.

Settings, character selection, saves, ScriptHook, dinput8 and unrelated mods are preserved. Use the manual instructions for legacy or personalized builds. **GitHub releases** opens the latest release notes and download links.

## Start a co-op session

In the Windows settings application, choose **Connection → Direct IP** for the existing server modes.

### Online Co-op

Use **Connection → Online Co-op** before starting Story Mode. Both players need the full Windows package. No platform login is required. Save your player name on Direct IP beforehand.

1. Host selects **Create room** for a private invite. For a public room, enter a name and tick **List my room publicly** first. Choose a strong password to restrict access. With no password, confirm that anyone can request access.
2. Once ready, select **Copy invite** and send the code privately. Share any password separately. A public listing exposes the code to everyone.
3. Guests paste the code or click **Browse rooms** and choose a room. Enter the password after selecting the room and click **Join room**.
4. For public rooms, the host checks the request tag with the guest and selects **Approve**. Wait for Connected on both PCs, then start Story Mode. Keep the launcher open. The launcher watches the host’s RDR2.exe. After that process exits, it disconnects guests and closes the listing. Use **Disconnect** to close the room earlier, including while waiting for the game to start. Each new room defaults to private. Your saved Direct IP profile stays separate.

Only play with people you trust. Direct WebRTC connections can reveal IPs to peers. Anyone can request access to a public room without a password. Hosts can kick or ban guests for the session. The password stays local and derives a different session key. An offline room and a wrong password can produce the same error. Voice availability is reported separately.

Operators can set RDR2COOP_SIGNAL_URL to an alternate WSS origin. Public listings require the updated room listener with GET /v1/online. Private and public hosts both require the listener to acknowledge the WebSocket header `X-Coop-Routes: 1` for host moderation. ICE can use temporary TURN credentials supplied by the updated server or a manually configured RDR2COOP_TURN_URL, RDR2COOP_TURN_USER and RDR2COOP_TURN_PASSWORD. Without TURN, some restrictive networks cannot connect. A room supports one host and three guests.

### Direct IP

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
```

On each guest, use:

```ini
[Coop]
RunServer=No
Server=192.168.1.10
Port=27460
Password=replace-with-a-private-password
PreferHost=No
```

Replace the example address with the actual host's LAN IP and choose your own
password. Merge settings into existing sections rather than duplicating them.
Keep the INI private because it can contain room passwords.

## In-game co-op menu

Open with **F10 twice** (default), or configure `[Keys] ServerBrowser`.
The Session tab always shows the current relay ping at the bottom right; `Ping: N/A` means the link is disconnected or no measurement is available yet.

| Tab | Available actions |
| --- | --- |
| Session | Host or manage the current session, mission party, emote wheel, satchel, money gifts and other session actions. |
| Games | Find or refresh LAN and online rooms. |
| Visuals | Friend nicknames, distance on labels, through-walls visibility, highlight range and host mission HUD. |
| Character | Select a supported guest character or restore the original story character. |
| Key Bindings | Reassign or disable co-op shortcuts immediately. |

Use **Q/E** or Tab to change tabs, Up/Down to select a row,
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
| F7 | Revive a nearby downed partner. |
| F8 | Reserved for legacy ScriptHook console. |
| F9 | Spectate a partner while down or dead (when enabled). |
| F10 | Show co-op status; press twice to open the menu. |
| F11 | Guest enRage nemeses (when supported). |
| F12 | Toggle session scoreboard. |
| U | Open text chat. |
| Hold T | Speak to everyone in the voice room; release to mute. |

Open **Key Bindings** in the session menu, select an action with Up/Down and press Enter. Press a letter, digit or function key. Esc cancels and Delete disables the selected shortcut. Changes apply immediately and are saved to the active INI. Free an occupied key before assigning it elsewhere. F8 and the Y/N invitation keys are reserved. Keep either Show status (double press) or Open session menu (single press) assigned.

You can also change keys in the Windows app or the INI. Set a shortcut to `None` to disable it; blank newly defaulted shortcuts use the default. Existing nonempty custom bindings are preserved. F12 may take a Steam screenshot; rebind it if necessary. Gameplay location pings have been removed; relay latency remains visible.

### Network synchronization defaults

For a fresh install or missing keys on the development build:

```ini
[Net]
SendHz=60
WorldHz=20
SmoothingMs=90
RetaskMs=75
VehicleMode=glide
```

For an existing installation, change `SmoothingMs` under `[Net]` in the active `RDR2Coop.ini` and restart the game. Each client controls its own playback. Start with 90 ms for internet play. Try 50 ms for a stable LAN or 110–140 ms for frequent bursts of late packets. Higher values also delay what you see. Keep the send rates unchanged while comparing settings.

Rates are targets, limited by the actual game tick. Smoothing is a floor: remote player playback can buffer more when packet timing is uneven, normally up to 200 ms unless you explicitly set a higher floor. The mod predicts player movement for at most 100 ms, clears stale transient poses and eases small prediction errors when packets return. Large jumps and model, seat or vehicle changes can still snap. RDR2's native movement and animation are approximate on the remote stand-in.

An upgrade keeps explicit INI values. Set the keys above on both machines if you want to test the new defaults. In a separate comparison, keep the same INI, route and connection on both builds to isolate the movement changes. If CPU/network load is high or the connection is unstable, try `SendHz=40` or increase smoothing (for example to 70 ms).

### Room registries

In the Windows settings app, open **Room registries** to add or delete base URLs.
The browser searches every configured registry plus LAN, and combines duplicate
endpoints. The first registry is used when announcing a public hosted room.
Use **Make primary** to change it. Delete all URLs for LAN-only discovery.
Save settings and restart the game. Only add registry services you trust.

### Wrong password or login paused

After five wrong game passwords, wait five seconds before retrying. Ten
failures in five minutes pause new joins from your IP for 15 minutes by
default. Other players on the same connection can share this cooldown.
Use **Connection → Test connection** to check how many seconds remain.
The test does not check your password or consume an attempt. Hosts can
adjust [password cooldowns](server/README-SERVER.md#password-cooldowns).

## Gameplay guide

### Shared missions and encounters

Use the same build on every PC. Join from free roam after Chapter 1. The host
starts missions and triggers encounters. Guests receive the host's streamed
NPCs and vehicles, mission markers and objective updates. Join the mission party
for supported cutscenes. Guest attacks on shared NPCs go back to the host.

Stay near the host. Distant areas can be empty, including while the host is
loading. Guests no longer start a second population when the host pauses or
rides away. Old Bubbles and OwnMissionsAsGuest settings are ignored.
Leaving the session restores local spawning and blocked mission start points.

The game still runs its own scripts. A mission already running in a guest save
is not cancelled. Scripted events outside the mission table and ambient
scenario system can still trigger, and individual dialogue and prompts may
differ. If you see duplicate quest actors, leave and load a free-roam save.

### Voice, revive and relayed player damage

In **RDR2-COOP.exe → Connection → Voice chat**, leave **Use game server for voice**
checked for a built-in host or [managed VPS](server/README-SERVER.md#managed-voice).
To use an independent Mumble 1.5 server, clear it and enter its IP or hostname,
TCP port and voice password. The address must match a trusted TLS certificate.
**Test voice** uses the current fields and briefly joins without
opening the microphone. It needs a free slot and an IP or hostname. For a local
host, start the room in Story Mode first. Save settings and restart the game.

The bottom-right microphone badge shows whether voice is live, muted, connecting, offline or off.
While another co-op player speaks, their name and a red microphone appear
above the badge, even outside name-tag range. Each incoming voice is leveled
separately and plays equally in both ears at any distance. Peaks are limited
when people talk together. Standalone Mumble users without a game player ID
can still be heard but have no in-game name badge.
Hold **T** to speak to the voice room and release to mute. Use **U** for text
chat. **Session → Voice chat** joins or leaves voice; the bundled Windows
guide covers optional Mumble setup. Voice uses a separate TCP port (64738 by
default), not the game’s UDP port. The F5 party list, Session roster and
overhead names show voice status.

**Voice troubleshooting** — Open `scripts/RDR2Coop.log` in the game folder
and search for `voice local`, `voice remote` or `voice host`. In PowerShell,
run this from the game folder while joining a room.

```powershell
Get-Content .\scripts\RDR2Coop.log -Tail 100 -Wait | Select-String 'voice (local|remote|host)'
```

| Last checkpoint or fault | What to check |
| --- | --- |
| `missing_helper` or `helper_exit` | Repair the full package and check for `RDR2Coop/Voice/RDR2CoopVoice.exe`. |
| `host_start` without `serving` | Check the bundled Mumble executable and whether another service already uses the voice port. |
| `tcp` | Check that Mumble is running and the configured TCP port is reachable from the game PC. |
| `tls` | For managed voice, verify the game password and game port. For independent voice, verify the hostname and trusted certificate. Check both clocks. |
| `login` or `rejected` | Check Mumble 1.5, the voice password, available slots and duplicate player sessions. |
| `session` then `playback` | Login succeeded. Check the Windows default output device if playback fails. |
| `online` then `pong` | Playback started and the server answered a keepalive. |
| `microphone` or **NO MIC** | You can still listen. Check Windows microphone access and the default input, then release and press **T** again. |
| `microphone_ready`, `audio_sent`, `audio_received` | The first capture start, outgoing packet and decoded incoming audio are logged once per session. These do not measure volume. |

Disconnected clients retry after four seconds. Repeated identical connection errors are
summarized every 15 attempts. Share only relevant voice lines when reporting a problem.

A help badge marks downed teammates. Press **F7** nearby to revive; the game
can show a revive gesture but falls back to reviving immediately if the
animation is unavailable.

**Session → Friendly fire** toggles `[Gameplay] FriendlyFire` (default
`Yes`). With the updated mod, `No` on either side blocks relayed hits
to the pair's player bodies. This also blocks NPC or animal damage reported
through that channel. It does not disable all local damage or PvP, or change
hit forwarding to shared NPCs, horses and other entities.

### Character selection

Select your guest character using **F10 → Character** in Story Mode. The in-game selector writes `RDR2Coop.character` next to the active INI; the Windows settings app leaves the selection unchanged. Actual switching requires a connected guest on foot in safe free roam. The host remains Arthur Morgan.

### Clothing and cutscenes (experimental)

Open **F10 twice → Character** as a guest on foot in free roam. Highlight an NPC
and press **Left/Right** to preview outfits directly. Keep cycling with Left/Right
or Q/E. **Enter** selects the character and outfit together. The game applies
the outfit after the character loads. **Esc** returns to the highlighted row
without changing your choice. The outfit choice lasts for the session.

Press **Enter** on a character in the list to open their own page.
Choose **Select [name]** to request the character, or **Clothes / cycle outfits**
in safe guest free roam. Q/E or Left/Right cycle only that model's native
outfit presets on a local stand-in. Up/Down turn it. Esc returns to that
character's page, and Esc again returns to the Character list. When you are
playing as the same selected NPC, wait for **Enter   Wear this outfit**. The
preview must render with a stable outfit hash and component count for half a
second. Inspect the front and back before choosing. Enter wears the outfit, returns
to the character page, and co-op shares the appearance with your partners.
In this submenu, other characters' clothes are preview-only.
Epilogue John can be previewed here and wears clothes through his story wardrobe.
Baths, haircuts and missions pause outfit changes. Some NPC models have limited
support for protagonist clothing and story animations.

The Character tab and individual character pages offer 22 profiled NPC guests and epilogue John.
The in-game selector checks whether the running game has each model. Micah Bell has stock
NPC settings. Reverend Swanson is excluded after a reported gameplay failure.
Older selections of either character fall back to Charles Smith.

On a guest's synchronized cutscene replay the mod attempts to clone the selected
character with their current appearance. If the scene already has that model
in its cast, the clone takes that role; otherwise it takes the host's lead
role on that guest's screen only. Arthur remains the host's actual story
protagonist. The original cast remains the fallback if the clone is unavailable.
Not every scene exposes a usable role, and model-specific animations, facial
performance and native wardrobe compatibility need in-game testing.

### Cutscene observers (experimental, host only)

With **Gameplay → Cutscenes** enabled, the connected host can press **F10 twice →
Session → Cutscene observers**. This saves `CutsceneObservers=Yes` under
`[Gameplay]` in `RDR2Coop.ini`. The default is off.

Start a mission party and stay within 30 metres of each other on foot. During
a stationary outdoor story scene the host may see up to three guests standing
behind the protagonist. These are temporary copies of the guests' current
models. They have no dialogue or story roles. Guest replay stays unchanged.

The mod looks for clear ground during the opening three seconds and skips
models already spotted in the nearby cast. A camera angle can leave an observer
outside the frame. Check `scripts/RDR2Coop.log` for `cutscene observers:` and
the individual guest's `visible` entry. After the scene ends or is skipped,
check that each guest appears only once and can move normally. To disable the
feature, turn the same setting off.

### Bandanas

On foot in safe free roam, guests can open **F10 twice → Character → their
current character** and choose **Raise bandana** or **Lower bandana**.
Supported models share the change through outfit sync. It can replace
neckwear, and switching outfits can replace the bandana. Arthur uses the
story controls.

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

The co-op HUD and menus use native RDR2 fonts. Use **F10 → Visuals** for live controls, or edit the corresponding INI keys:

```ini
[Visuals]
Names=Yes
NameDistance=Yes
NamesThroughWalls=Yes
NameRange=150
MissionTasks=Yes

[Keys]
NameHighlight=F4
```

With `NameDistance=Yes` each partner's name also carries their distance from
you, formatted like the party list (`Bob   42 m`, `Ann   1.5 km`). Toggle it
live with **F10 → Visuals → Distance on labels**. The launcher and game share
the saved INI setting.

Through-wall highlights display only teammate nicknames, not bodies or NPC
outlines. The default range is 150 m, with 50/100/150/200/300 m presets in the
menu. The guest mission HUD shows the host's cached objective when the game
exposes it; some missions do not populate the cache. Stale or completed
mission snapshots are hidden/cleared. The guest display does not control
the host's mission scripts. The host sends objective snapshots to all connected
guests, including late joiners and guests outside the party. The HUD says
**HOST OBJECTIVE**, not an internal ID like `SALOON1`. No objective appears
when the game provides no text. This does not mirror the full mission UI,
journal, every interaction prompt or every native map blip.

**Radar:** teammate, shared waypoint and supported race, encounter and mission
markers can appear at the radar edge when distant. The teammate marker follows
the last reported position until an entity marker can attach. If troubleshooting,
check a teammate on either side of the roughly 400 m streaming boundary and
confirm that one marker remains visible and clears on disconnect.

**Mounted aim:** with `[Visuals] Aiming=Yes`, a supported gun aim pose can show
on a remote rider or seated passenger and stop when aim is released or goes
stale. The mod uses native animation tasks; aim, climbing and shared-horse
movement still need a two-player check. Test a low fence, then aim/release
while moving on horseback as rider and passenger.

## Windows settings app

The launcher shows a short help line above each tab. Use **Connection → Test connection** to probe UDP discovery and protocol compatibility without joining or verifying the password. Use **Diagnostics** for local installation checks and logs, **Room registries** for discovery URLs, and **Network** for pacing and smoothing. The launcher can install or repair missing files from an extracted package and uninstall recognized co-op files with confirmation. Character and outfit selection are in-game, not Windows settings. Keep the EXE and its .config file together.

See the [settings app guide](tools/CharacterPicker/README.md) for connection profiles and diagnostics.

## Dedicated and mock servers

For an independent online room list for this fork, see the [Go room registry](room-registry/README.md). It implements the existing discovery API and can be deployed on your own VPS without changing the UDP relay.

### Dedicated relay

Most groups can use the built-in UDP relay. An always-on process on a VPS
or spare PC can keep the room reachable without running the game.
Choose the [Python relay and systemd service](server/README-SERVER.md) or the
[standalone .NET 9 relay](server-csharp/README.md). Every client, including
the story host, connects to the dedicated address with `RunServer=No`.
Use a long shared password and allow the configured UDP port (27460 by
default). A room registry is HTTP(S) discovery, not a relay or a port test.
If hosting at home without working inbound IPv4/forwarding, use a reachable
relay or an agreed private network.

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
It simulates player state only. Use
`python3 mock_server.py --help` for model/distance/rate options.

## Troubleshooting

### A room won't join

If the password is rejected, reopen **F10 twice → Games**, press **R** to refresh and reselect the room before re-entering the password. If the room is missing, verify that both sides use the same registry or LAN and compatible builds. Try its direct address and UDP port in **Connection**. A failed discovery probe points to a different problem than a rejected password; include the local network log if reporting either one.

### Character invisibility, bathing and haircuts

For NPC guests, use **Character → [character name] → Clothes / cycle outfits** to preview and wear a model-specific outfit in free roam. If the body or clothes look wrong, close the preview, stand on foot in free roam
and choose **Character → [current NPC] → Restore default clothes**. This clears
the saved session choice and requests the first native preset after checking it
exists. A persistently empty outfit also falls back to the default in safe free
roam. When the game cannot read every component or the outfit exceeds the
48-piece network limit, friends keep the last shared look. Enable Network
debugging and look for `guest_outfit_sync_deferred` if a friend sees old clothes. John uses the native protagonist system and his
bath compatibility on a switched Arthur save remains under investigation.

Before reproducing, select **F10 → Character → Appearance diagnostics (60 seconds)**.
Attempt to change clothes, take a bath or visit a barber, then export
**Session → Connection details**.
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

In game, open **F10 → Session → Connection details** to see connection status, host/guest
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

For retry details and traffic counts, set **Network → Network Debug** to **Yes**
in the launcher, save and restart RDR2. The INI equivalent is `[Net] NetworkDebug=Yes`.
Older installations can still read this setting from `[Testing]` until a value is saved under `[Net]`.
Inspect logs before sharing and never include passwords or private
connection settings. Report fork-specific issues at
[GitHub Issues](https://github.com/Palanti-r/RDR2-COOP-MODE/issues).

## Build from source

Packaging the Windows launcher also requires Go 1.25.7 or newer for the peer helper.

Requirements for the Windows package: Git, Python 3 and the .NET 9 SDK.

```sh
git clone https://github.com/Palanti-r/RDR2-COOP-MODE.git
cd RDR2-COOP-MODE
python3 tools/CharacterPicker/build-package.py
```

The output is `dist/RDR2-COOP.zip`. For individual DLLs, the full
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

### Blank gameplay radar

If the small radar shows no terrain and only the compass letters, while the satchel map (B) and the full map render normally, open the game's Settings > Display > Radar and set it to Regular. This is a game-side setting; the co-op mod does not change it.
