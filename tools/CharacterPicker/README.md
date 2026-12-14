# RDR2 Co-op Settings for Windows

Use `RDR2-COOP.exe` to set up a guest or host connection, and edit co-op settings. Character selection is available only in the game. The app remembers both connection profiles when you switch between them. Each tab has a short help line above its controls.

## Download and install

Open the [Build Windows settings app workflow](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml), choose a successful run, and download **RDR2-COOP.zip** under **Artifacts**. Use a published [release](https://github.com/Palanti-r/RDR2-COOP-MODE/releases) for a stable build. For recent fixes use a successful run for the commit you want; maintainers can also start the workflow manually.

Extract the ZIP, open `RDR2-Coop/`, and copy `dinput8.dll`, `ScriptHookRDR2.dll`, `RDR2Coop.asi`, the complete `RDR2Coop/` directory, `RDR2-COOP.exe` and its `.exe.config` beside `RDR2.exe`. Copy `scripts/RDR2Coop.ini` only if missing. No separate setup EXE is included. Check that the bundled ScriptHookRDR2 supports your game version. Follow `README-SETTINGS.txt` and `README-WINDOWS.txt` for upgrade, backup and legacy-loader precautions. Open the picker in the game folder; it uses .NET Framework 4.8.

### Install, update and remove

- **Fresh install or repair:** close the game and run the picker from the extracted `RDR2-Coop/` folder. Choose **Install co-op…** and select the game folder. It copies missing files and refuses to overwrite different co-op binaries. A fresh install or repair with no active INI creates `scripts/RDR2Coop.ini` from the default embedded in the EXE. The game reads the editable on-disk file, and the launcher preserves any existing active INI.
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

Both Windows builds embed the repository's [complete model table](Data/metapeds.ymt) in `RDR2-COOP.exe`. The table contains 23 playable NPC guest profiles, including Sadie Adler. The installer offers 22 NPCs. Reverend Swanson is excluded after a reported gameplay failure, and Micah Bell uses stock NPC settings. In the game's **Character → [character name] → Clothes / cycle outfits** submenu you can preview the outfits each guest model exposes.

Every standard ZIP embeds Lenny's Mod Loader from the repository's pinned copy in `third_party/lml/`. To embed a different LML archive in a personal picker instead, put the original `lml_rdr_beta_11.zip` in a folder and run `python3 tools/CharacterPicker/build-package.py --character-mods-dir <folder>`. Optionally include `ScriptHookRDR2_1.0.1491.17.zip` for manual extraction of its bin files when compatible with your game. The personal output is `dist/RDR2-COOP-Local.zip`. On a PC with co-op installed, you can run that package's picker EXE on its own.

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

The Windows ZIP includes the complete 22-guest replacement in `RDR2-Coop/lml/RDR2CoopPlayableCharacters/`. Copy the contents of `RDR2-Coop` beside `RDR2.exe` for a fresh manual install. The new launcher installer and updater also add the pair when both files are missing. The ZIP also embeds Lenny's Mod Loader Beta 11, which the launcher installs automatically with the profiles. Back up custom replacements before copying files manually.

Use the launcher to install LML or merge profiles into an existing installation.

1. Close RDR2. Open **Install character mods** in the picker. Choose the folder containing `RDR2.exe` if prompted.
2. Standard builds embed the loader and install it automatically. If the picker asks for Lenny's Mod Loader (older builds), use its Beta 11 ZIP or unpacked folder.
3. Leave **All built-in guests** selected and click **Install**. The picker installs the complete population table and its LML manifest under `lml/RDR2CoopPlayableCharacters/`. On an existing installation, it merges the selected guest rows and saves a backup before changing the table.
4. Restart RDR2, join as a guest in Story Mode and choose your character from **F10 → F10 → Character**. If several mods replace `metapeds.ymt`, give the co-op replacement priority in LML.

Installing NPC profiles no longer marks them as native-only for reloads. On-foot recovery stays available by default with `GuestReloadFix=Yes`; Arthur and both John presets use the game's own reload behavior. The experimental guest profiles leave the animation group empty, matching Arthur and epilogue John in the bundled table. The on-foot recovery fallback can still complete a reload without a visible animation.

The updater preserves existing profiles. To apply this change, close RDR2 and use **Install character mods → All built-in guests → Install** in the updated launcher. Select a single guest instead to test one row first. Restart RDR2 after installation.

To check a guest in free roam, fire one round on foot, reload with spare ammo,
and switch between two carried weapons. With a depleted Health Core, use a
provision that restores it. Check the health ring separately by leaving combat
with a full core and a partly depleted ring. After a bath or haircut, check
the guest, a nearby pedestrian and a horse on both players' screens.

To undo a first install, disable the co-op profile in LML. To undo a merge,
close the game and restore the saved backup to the original `metapeds.ymt` path.
Use **General → Guest Native Only Reload Models** to opt a specific NPC out of the stalled refill while keeping the native retry.

### Experimental animation compatibility test

For guests with broken movement, reloads or interactions, open **Install character mods** and click **Install experimental animation resources (ZIP)**. Select the original Playable Individual VDL Gang Members ZIP (the tested version 2 archive) or the extracted eight-file companion test ZIP. This is separate from the built-in model-table install.

The installer verifies the sizes and SHA-256 hashes of the eight shared resources from the original archive, including identical copies in nested character folders. It installs them at their original `lml/replace/update_1/common/data/` paths, does not overwrite different files, and reuses identical files. Keep a backup of your LML folder before testing. Other LML mods can still replace the same game resources via their own manifests; check priorities if needed. No new third-party data is embedded in the EXE.

The result dialog lists only newly installed paths for rollback. Save that list; close RDR2 and remove those files to undo the test. The existing model table and reload settings are not changed. Test Charles, Dutch and Mary-Beth first, then confirm the previously working guests still behave normally. These resources affect global game animations and interactions; the fix is experimental and needs live-game verification.

## Use the emote wheel

Press **F10 twice** in Story Mode and choose **Session → Emote wheel**. Move the mouse or right stick, or press the arrow keys, to highlight a segment of the translucent wheel. The cursor stays hidden and the selected gesture's name appears in the center. Click or press **Enter** to play it, or press **Esc** to close the wheel.

The default direct shortcut is **F1**. To change it, set **Key bindings → Emote Menu**, click **Save settings**, and restart RDR2. Hold the shortcut, choose a gesture, and release it to play. Emotes sync with your partners in a connected session.

## Troubleshooting

If the co-op menu gives no response, open **Diagnostics** and choose the folder containing `RDR2.exe`. This works even when the INI is missing.

1. Click **Refresh diagnostics**. **Installation** checks essential installed loader and ScriptHook files and core runtime files, without a version-specific list of every bundled .NET DLL. It also detects an older legacy install that can take precedence over the standard loader.
2. Click **Enable debug logging**, then restart RDR2 and load Story Mode. Try the menu shortcut again. The mod records whether it received the key and opened the menu in `scripts/RDR2Coop.log`.
3. Return to the picker, click **Refresh diagnostics**, and open **Recent logs**. You can use **Copy report** to copy the checks and recent log lines for troubleshooting.

- If the app opens with empty settings, use **Browse** and check that the path points to the game's INI. The repository's sample INI is a separate file.
- If an in-game character choice appears saved but the model stays the same, confirm that the updated mod DLL is installed and that you are a guest on foot outside a mission or cutscene.
- If you prefer to select a guest character manually, remove `RDR2Coop.character` and use the `GuestCharacter` setting in the [mod configuration](../../RDR2Coop.ini).

### Troubleshoot a connection

In **Diagnostics**, click **Refresh diagnostics** and open **Network log**. The mod records join attempts, refusals, reconnects, room discovery, and host startup and UPnP results in `scripts/RDR2Coop.Network.log`. **Copy network log** copies the latest entries from that file. It records status codes and counts and omits IP addresses, player names, room names, passwords, and chat. This log is stored locally.

For retry details and packet and byte counts, click **Enable detailed network logging**, restart RDR2, repeat the connection attempt, and refresh the log. This sets `NetworkDebug=Yes` under `[Testing]` in the installed INI. The mod keeps the last rotated log as `RDR2Coop.Network.log.previous` in the same folder.

## God Mode / Debug (fork development)

In the game, open **F10 twice > Session > Native Trainer / God Mode** to enable native invincibility for ten minutes, heal the local player, or disable all debug actions. This menu has no separate hotkey. It uses the same restricted local debug request as the launcher. No external NativeTrainer.asi is bundled.

Open **God Mode / Debug** for local testing, live status and log export. Change characters through the in-game Character tab instead.

For invincibility and healing run `py server/mock_server.py` on the game PC and join its external loopback relay (127.0.0.1, port 27460, password mock-test, RunServer=No). Disable public listing. God mode has a ten-minute lease and is released on disconnect, unsafe gameplay, expiry or mod unload. Healing expires in 15 seconds. Ordinary remote peers and the built-in relay are blocked. The local status panel reports the installed mod version, role, players, selected model and god mode state; the log export copies the current redacted network log beside RDR2.exe. The files `RDR2Coop.debug-request` and `RDR2Coop.debug-status` sit next to the active INI; no network debug commands are accepted.

The package uses the checksum-pinned upstream 0.9.0-beta.8.7 loader and runtime. The rebuilt fork DLLs and launcher use the repository VERSION.

### Test the real guest model without a second game

Start the mock server with `py server/mock_server.py --mock-host`. In your game INI use `RunServer=No`, `Server=127.0.0.1`, `Port=27460`, `Password=mock-test`, `PreferHost=No`, and **under [Gameplay], HostWorld=No**. This mode reserves the host seat for MockStatic. It sends its player state but has no simulated story, NPC world or missions. The real game is the guest, so the existing safe runtime character switch can be exercised. Use a disposable save and restart/reload to restore your original character.
