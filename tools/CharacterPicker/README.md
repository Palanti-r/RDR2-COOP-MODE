# RDR2 Co-op Settings for Windows

Use `RDR2-COOP.exe` to set up a guest or host connection, and edit co-op settings. Character selection is available only in the game. The app remembers both connection profiles when you switch between them. Each tab has a short help line above its controls.

## Download and install

Open the [Build Windows settings app workflow](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml), choose a successful run, and download **RDR2-COOP.zip** under **Artifacts**. Use a published [release](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) for a stable build. For recent fixes use a successful run for the commit you want; maintainers can also start the workflow manually.

For a fresh install, copy the contents of the extracted `RDR2-Coop/` folder beside `RDR2.exe`. Keep your existing settings and working shared loaders when updating. No separate setup EXE is included. Check that the bundled ScriptHookRDR2 supports your game version. Follow `README-SETTINGS.txt` and `README-WINDOWS.txt` for upgrade, backup and legacy-loader precautions. Open the picker in the game folder; it uses .NET Framework 4.8.

### Install, update and remove

- **Fresh install or repair** — Copy the files from the ZIP. Use Diagnostics to identify missing files before repairing an existing installation.
- **Update:** use the manual copy above and follow the bundled `README-WINDOWS.txt`. Preserve your INI, character selection, backups and any newer working ScriptHook files. Use only one co-op loader.
- **Uninstall:** with the game closed, choose **Uninstall co-op…** and confirm the target folder. Keep the shared-files box unchecked if other mods use ScriptHook, the ASI loader or LML. Backups and story saves remain; save any INI or logs you want to keep first.

## Build the ZIP locally

Install the .NET 9 SDK and Python 3. Run this from the repository root:

```sh
python3 tools/CharacterPicker/build-package.py
```

On Windows, use `py` in place of `python3` if needed. The builder verifies the upstream Windows ZIP against its pinned SHA-256 and uses the included ScriptHookRDR2DotNet API to compile the legacy DLL. It rebuilds the two mod DLLs, updates the packaged settings and instructions, adds the settings app, excludes the two setup EXE files, and verifies every retained file in `dist/RDR2-COOP.zip`. All other unmodified upstream files are preserved byte-for-byte. [Matching upstream release](https://github.com/BigCheeseThe3st/rdr2-coop/releases/tag/v0.9.0-beta.8.7)

Place `RDR2-COOP.exe` next to `RDR2.exe` to find the installed INI automatically. If you open the app from another folder, select the game directory under **Diagnostics** or click **Browse** and select the INI inside your game installation.

### Personal all-in-one Windows ZIP

To include just your own ASI loader, use `python3 tools/CharacterPicker/build-package.py --dinput8 '/path/to/dinput8.dll'`. The local ZIP includes it as `RDR2-Coop/dinput8.dll`; obtain compatible `ScriptHookRDR2.dll` separately. The standard ZIP includes both repository checksum-pinned DLLs.

The builder creates the complete guest replacement from the [model table](Data/metapeds.ymt). Standard builds use the five verified LML runtime files in `third_party/lml/`. To use your own original `lml_rdr_beta_11.zip`, run `python3 tools/CharacterPicker/build-package.py --character-mods-dir <folder>`. This produces `dist/RDR2-COOP-Local.zip`.

## Room registries

Open **Room registries** to add or delete HTTP(S) base URLs. Use **Make primary**
to choose which registry receives public host announcements. Discovery searches
all entries plus LAN, and combines duplicate room endpoints. Delete all entries
for LAN-only discovery. Save settings and restart RDR2. Use trusted registries
only; they receive discovery requests and the primary receives public room metadata.

## Join or host a room

Open **Connection** and choose a mode.

| Mode | What to enter |
| --- | --- |
| **Guest** | Your player name and your friend's server address, port, and room password. Leave the address blank to join from the in-game co-op menu. |
| **Host** | Your player name, room name, port, and room password. You can enable UPnP to request port forwarding and enable the online listing so friends can find your room. |

Click **Save settings** and restart RDR2. The selected mode becomes active. Both profiles are kept in the INI, including their separate room passwords, so keep your installed INI private.

The other tabs cover general settings, visuals, gameplay, convenience, networking, key bindings, games, and advanced options. Select a row to read its description. These settings apply in either mode and also take effect after a restart.

### Test a connection

In **Connection**, enter the address or hostname and UDP port, then choose
**Test connection**. It checks room discovery, protocol and occupancy
without joining or validating the password. Host mode tests localhost while
the game relay is running. To verify public reachability, run the guest
probe from outside the host's network; a working local probe is not a WAN test.

### Network settings

The current development defaults are 60 Hz player and 20 Hz world targets,
50 ms smoothing and 75 ms retask. Existing INI values are preserved on upgrade.
See the [network defaults](../../GUIDE.md#network-synchronization-defaults)
before changing settings, and restart the game after saving.

## Character selection

Join as a guest in Story Mode, stand on foot in safe free roam, press **F10 twice**, and choose a character from the **Character** tab. The launcher no longer changes character models or writes the live character override. Existing selections are preserved. The host remains Arthur Morgan; use a disposable save when testing NPC models. On selecting an NPC guest, the game waits for a stable, safe model and applies that model's native outfit preset 0 (the first outfit in Clothes), once. Reselect the current NPC to restore its default. John (PLAYER_THREE) retains his native wardrobe. No continuous reset of populated clothing.

### Install the built-in guest profiles

Copy the contents of `RDR2-Coop/` beside `RDR2.exe`. The loader files and `lml/RDR2CoopPlayableCharacters/` are ready to use. The launcher reports missing files in Diagnostics. The updater preserves existing profiles. Back up custom replacements before copying files manually.

Restart RDR2, join as a guest in Story Mode and choose your character from **F10 → F10 → Character**. If several mods replace `metapeds.ymt`, check LML priority. On-foot recovery may still complete a reload without a visible animation.

To check a guest in free roam, fire one round on foot, reload with spare ammo,
and switch between two carried weapons. With a depleted Health Core, use a
provision that restores it. Check the health ring separately by leaving combat
with a full core and a partly depleted ring. After a bath or haircut, check
the guest, a nearby pedestrian and a horse on both players' screens.

To disable guest profiles, disable the co-op replacement in LML.

## Use the emote wheel

Press **F10 twice** in Story Mode and choose **Session → Emote wheel**. Move the mouse or right stick, or press the arrow keys, to highlight a segment of the translucent wheel. The cursor stays hidden and the selected gesture's name appears in the center. Click or press **Enter** to play it, or press **Esc** to close the wheel.

The default direct shortcut is **F1**. To change it, set **Key bindings → Emote Menu**, click **Save settings**, and restart RDR2. Hold the shortcut, choose a gesture, and release it to play. Emotes sync with your partners in a connected session.

## Troubleshooting

If the co-op menu gives no response, open **Diagnostics** and choose the folder containing `RDR2.exe`. This works even when the INI is missing.

1. Click **Refresh diagnostics**. **Installation** checks essential installed loader and ScriptHook files and core runtime files, without a version-specific list of every bundled .NET DLL. It also detects an older legacy install that can take precedence over the standard loader.
2. Load Story Mode and try the menu shortcut again.
3. Return to the picker, click **Refresh diagnostics**, and open **Recent logs**. You can use **Copy report** to copy the checks and recent log lines for troubleshooting.

- If the app opens with empty settings, use **Browse** and check that the path points to the game's INI. The repository's sample INI is a separate file.
- If an in-game character choice appears saved but the model stays the same, confirm that the updated mod DLL is installed and that you are a guest on foot outside a mission or cutscene.
- If you prefer to select a guest character manually, remove `RDR2Coop.character` and use the `GuestCharacter` setting in the [mod configuration](../../RDR2Coop.ini).

### Troubleshoot a connection

In **Diagnostics**, click **Refresh diagnostics** and open **Network log**. The mod records join attempts, refusals, reconnects, room discovery, and host startup and UPnP results in `scripts/RDR2Coop.Network.log`. **Copy network log** copies the latest entries from that file. It records status codes and counts and omits IP addresses, player names, room names, passwords, and chat. This log is stored locally.

For retry details and packet and byte counts, set **Network → Network Debug** to **Yes**, save settings, restart RDR2, repeat the connection attempt, and refresh the log. This sets `NetworkDebug=Yes` under `[Net]` in the installed INI. The mod keeps the last rotated log as `RDR2Coop.Network.log.previous` in the same folder.

## God Mode / Debug (fork development)

In the game, open **F10 twice > Session > Native Trainer / God Mode** to enable native invincibility for ten minutes, heal the local player, or disable all debug actions. This menu has no separate hotkey. It uses the same restricted local debug request as the launcher. No external NativeTrainer.asi is bundled.

Open **God Mode / Debug** for local testing, live status and log export. Change characters through the in-game Character tab instead.

For invincibility and healing run `py server/mock_server.py` on the game PC and join its external loopback relay (127.0.0.1, port 27460, password mock-test, RunServer=No). Disable public listing. God mode has a ten-minute lease and is released on disconnect, unsafe gameplay, expiry or mod unload. Healing expires in 15 seconds. Ordinary remote peers and the built-in relay are blocked. The local status panel reports the installed mod version, role, players, selected model and god mode state; the log export copies the current redacted network log beside RDR2.exe. The files `RDR2Coop.debug-request` and `RDR2Coop.debug-status` sit next to the active INI; no network debug commands are accepted.

The package uses the checksum-pinned upstream 0.9.0-beta.8.7 loader and runtime. The rebuilt fork DLLs and launcher use the repository VERSION.

### Test the real guest model without a second game

Start the mock server with `py server/mock_server.py --mock-host`. In your game INI use `RunServer=No`, `Server=127.0.0.1`, `Port=27460`, `Password=mock-test`, `PreferHost=No`, and **under [Gameplay], HostWorld=No**. This mode reserves the host seat for MockStatic. It sends its player state but has no simulated story, NPC world or missions. The real game is the guest, so the existing safe runtime character switch can be exercised. Use a disposable save and restart/reload to restore your original character.
