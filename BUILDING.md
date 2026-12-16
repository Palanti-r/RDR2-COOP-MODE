# Building RDR2 Co-op from source

If you already have RDR2 Co-op installed and want to try guest character selection, build just the mod DLL. If you need the Windows loader and bundled runtime too, use the [full Linux build](#build-the-full-game-files-on-linux).

## Code and runtime at a glance

The game-native layer in `src/Mod/` reads the host's RDR2 state, renders
remote stand-ins and calls native tasks. `src/Net/` contains shared protocol,
room discovery and playback policies. Game clients connect over UDP to the
built-in, Python or standalone C# relay. The HTTP registry only advertises
endpoints for discovery; it is not on the UDP data path. The Windows settings
app edits the local INI and manages game-folder files; it is not required for
the game to run after installation.

When updating motion or aim, keep visual snapshots and native task ownership
separate. Unit tests can cover late snapshots, pose expiry and playback
transitions; only a host/guest game test can confirm that native animations
look right.

## Get the source

Install Git and the [.NET 9 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/9.0) on your build computer. The SDK includes the compiler. You can build the mod DLL on Windows, macOS, or Linux and copy it to the computer where you play.

Clone this repository with a GitHub account that has access, or open a terminal in your existing clone. Run the build commands from the repository root, where `RDR2Coop.ini` and `build.sh` are located.

```sh
git clone https://github.com/Palanti-r/RDR2-COOP-MODE.git
cd RDR2-COOP-MODE
dotnet --list-sdks
```

Check that the SDK list includes a `9.0.x` entry.

## Build and install only the mod DLL

Use the target that matches the RDR2 Co-op loader installed in the folder containing `RDR2.exe`.

### Standard loader (.NET 9)

Use this target if the game folder contains `RDR2Coop.asi` and the `RDR2Coop/` folder.

```sh
dotnet build src/RDR2Coop.csproj -c Release -p:TargetFrameworks=net9.0
```

Close the game and back up the installed DLL. Copy `src/bin/Release/net9.0/RDR2Coop.dll` to `<game folder>/RDR2Coop/RDR2Coop.dll`. This replacement assumes the loader, API, and runtime came from the release corresponding to this source snapshot.

### Legacy ScriptHookRDR2DotNet V2 loader (.NET Framework 4.8)

Download [ScriptHookRDR2DotNet V2 2.2.0](https://github.com/Halen84/ScriptHookRDR2DotNet-V2/releases/tag/2.2.0). Extract `ScriptHookRDRNetAPI.dll` from the archive to `lib/ScriptHookRDRNetAPI.dll` in the repository. Create `lib/` if needed. The SDK restores the .NET Framework 4.8 reference assemblies from NuGet.

```sh
dotnet build src/RDR2Coop.csproj -c Release -p:TargetFrameworks=net48
```

Close the game and back up the installed DLL. Copy `src/bin/Release/net48/RDR2Coop.dll` to `<game folder>/scripts/RDR2Coop.dll`. This setup uses ScriptHookRDR2, ScriptHookRDR2DotNet V2 2.2.0, and .NET Framework 4.8 at runtime. Keep only one RDR2 Co-op loader setup active. Set `UpdateCheck=No` under `[Coop]` if you want to keep using the legacy loader, since the upstream update can migrate it to the standard loader.

If restore reports `NU1301` or `NU1900`, check that your build computer can reach `https://api.nuget.org/v3/index.json` and retry. If the compiler cannot find `ScriptHookRDRNetAPI`, check the filename and location under `lib/`.

### Personal-use Windows ZIP with ScriptHookRDR2

To bundle only your own copy of the pinned ASI loader, run:

```sh
python3 tools/CharacterPicker/build-package.py --dinput8 '/path/to/dinput8(2).dll'
```

This produces `dist/RDR2-COOP-Local.zip` containing `RDR2-Coop/dinput8.dll` regardless of the input filename. A compatible `ScriptHookRDR2.dll` is still required separately. The standard build instead uses both checksum-pinned DLLs from `third_party/scripthook/`.

The standard Windows copy-to-game package includes both `dinput8.dll` and `ScriptHookRDR2.dll`. Check compatibility with the installed game version. It no longer includes the Windows setup EXE.
For a local personal-use ZIP, place your separately obtained `dinput8.dll`
and `ScriptHookRDR2.dll` together in a directory outside the repository:

```sh
python3 tools/CharacterPicker/build-package.py --scripthook-dir /path/to/scripthook
```

This produces `dist/RDR2-COOP-Local.zip` with both DLLs at the top
of the `RDR2-Coop/` folder. The builder checks their SHA-256 against the
reviewed input pair and verifies their bytes inside the ZIP. A different
ScriptHook version requires reviewing and updating the pinned hashes.
The normal CI build is unchanged and does not upload this local ZIP.
Do not redistribute the third-party DLLs without the copyright holder's permission.

## Build the standard Windows ZIP

From the repository root with Python 3 and the .NET 9 SDK:

```sh
python3 tools/CharacterPicker/build-package.py
```

The builder uses a checksum-pinned upstream Windows package as its loader/runtime base, rebuilds both fork mod DLLs and the launcher, and adds the packaged player/install documentation. The standard build also embeds the repository's pinned Lenny's Mod Loader Beta 11 copy from `third_party/lml/` as `CoopLmlBeta11.zip`, so the launcher installs the loader together with the character profiles. The standard output is `dist/RDR2-COOP.zip`; CI publishes it under **Artifacts** before any release publishing step. Both old standalone setup executables are excluded. The extracted launcher installs missing files; use a manual update when binaries differ. For an optional personal package and external prerequisites, see the [settings app guide](tools/CharacterPicker/README.md#build-the-zip-locally).

### Voice in the Windows ZIP

The package builder uses `cabextract` and `msitools` on Linux to extract the checksum-pinned Mumble 1.5.939 server and licenses. Install both tools before running `python3 tools/CharacterPicker/build-package.py`. The build restores the locked voice dependencies and puts the helper and server under `RDR2Coop/Voice` in the install and uninstall manifest.

Run `dotnet run --project voice-tests -c Release -f net9.0 -- /path/to/mumble-server` with Mumble 1.5 to check two-way audio on loopback. Windows CI uses the packaged server and the net48 client.

## Configure the mod

### Windows settings app

The [Windows settings app guide](tools/CharacterPicker/README.md) covers setup, profiles, and the in-game character selection workflow.

Install the updated mod DLL for your loader using the instructions above. Then build the settings app with the .NET SDK:

```sh
dotnet build tools/CharacterPicker/RDR2-COOP.csproj -c Release
```

Open `tools/CharacterPicker/bin/Release/net48/RDR2-COOP.exe` on Windows. It uses .NET Framework 4.8. To have it find your settings automatically, place the EXE in the folder containing `RDR2.exe`. You can also start it from another folder and browse to the game's `scripts/RDR2Coop.ini`.

In **Connection**, choose **Guest** to join a room or **Host** to start your own. Enter the guest room address, port, and password, or the host room name, port, and password. Host settings also include online listing and UPnP. You can leave the guest address blank and join from the in-game menu.

Use the other tabs to edit appearance, gameplay, convenience, network, key bindings, games, and testing options. **Save settings** writes the selected role and settings to `RDR2Coop.ini`. It remembers both connection profiles. Restart RDR2 for these settings to take effect.

Guests choose models in the in-game **Character** tab while on foot in free roam. The selection is saved as `RDR2Coop.character` beside the INI and overrides `GuestCharacter`. To use the manual setting again, remove that file.

### NPC guest weapon reloading

Some gang NPC models lack the player's reload animation group. With
`[Coop] GuestReloadFix=Yes` (the default), press your normal Reload control
(R on the default keyboard mapping) on foot or fully seated as the rider with a single gun drawn.
After 2 seconds with the same gun and ammo count, co-op requests the game's
reload task once if the character isn't already reloading. Repeated taps
share the pending request. On horseback only the native retry is available.
Changing horses, mounting or dismounting cancels any pending request. The
request and retry logs include the mount handle (zero on foot).
On foot, if the clip still stalls, the existing instant
refill can run after 4 seconds, provided the guest has enough ammo for a full
clip. A partial reserve uses only the native retry. Older launchers automatically
populated `GuestNativeReloadModels`; those entries no longer disable recovery.
Use `GuestNativeOnlyReloadModels` to explicitly allow only the native retry for
selected guest model IDs.

A round entering the clip, a weapon or ammo change, shooting or leaving safe
free roam cancels the pending attempt. Arthur, both John presets, dual-wield and
passenger reloads use the game's own controls. Look for `guest_reload_skip`,
`guest_reload_request`, `guest_reload_retry` or `guest_reload_recovery` in
`RDR2Coop.log` when testing; a skip line names the gate that dropped your
Reload press. The reload task
requires the game to have a compatible animation for that model.
[RedM report on reloading after a model swap](https://forum.cfx.re/t/redm-guns-not-reloading/2338748/3)

The Windows picker installs built-in guest weapon and health settings through
**Install character mods**. Every installed guest gets the player weapon
animation group, which the game needs for walking reloads on NPC models. It
writes one complete LML population override and merges selected guest rows on
later installs.
[Installation instructions](tools/CharacterPicker/README.md#install-the-built-in-guest-profiles)

### Select a guest character manually

In the game's existing `scripts/RDR2Coop.ini`, edit the `[Coop]` section and keep your server and password settings. For Sadie Adler, use:

```ini
GuestCharacter=CS_MRSADLER
AppearAs=
```

For another character, copy a model name from the commented presets in the repository's [RDR2Coop.ini](RDR2Coop.ini). Keep a single active `GuestCharacter` line. Leaving `AppearAs` empty lets your friend see the model you control.

1. Start RDR2 in Story Mode from a separate free-roam test save.
2. Have your friend host, then join their room as a guest and stand on foot in free roam.
3. Check for the `Guest character: CS_MRSADLER` subtitle. Confirm you can control the character and your friend sees the same model.

The manual setting is read when the mod starts. With a guest character selected, you stay in your own story world while connected. To go back to your story character, clear `GuestCharacter`, restart the game, and load your original save.

## Build the full game files on Linux

The release build expects the .NET 9 SDK, Mono with the Roslyn `csc` compiler and .NET 4.8 reference assemblies at `/usr/lib/mono/4.8-api`, Zig, Python 3, Bash, `curl`, and `bsdtar`. Use the Zig toolchain specified in [host/build.sh](host/build.sh) or set `ZIG` to the path of a compatible executable. The toolchain cross-compiles the loader for Windows x64. The script fetches the ScriptHookRDR2DotNet build reference if needed, and NuGet supplies the runtime and compatibility packages.

```sh
ZIG=/absolute/path/to/zig ./build.sh
```

The script recreates `dist/` and runs the automated tests. For a fresh standard-loader installation, follow the `INSTALL` section in [README-PLAYERS.txt](README-PLAYERS.txt) using `dist/RDR2Coop.asi`, `dist/RDR2Coop/`, and `dist/scripts/RDR2Coop.ini` as the build outputs. Keep your existing INI when updating. For an existing legacy installation, use `dist/shdn/scripts/RDR2Coop.dll` as the replacement DLL.

### Game files and release artifacts

| File in the download | Source | Built by |
|---|---|---|
| `RDR2Coop.asi` (the loader: hosts .NET 9 inside the game, replaces ScriptHookRDR2DotNet's native part) | `host/RDR2Coop.cpp` | `host/build.sh` (zig, cross-compiled; `host/` says the version) |
| `RDR2Coop/RDR2Coop.Core.dll` (script scheduling, natives, memory, keys, log) | `api/Core` (port of ScriptHookRDR2DotNet V2's core) | `api/Core/RDR2Coop.Core.csproj` |
| `RDR2Coop/RDR2Coop.Api.dll` (the RDR2, RDR2.Native, RDR2.Math, RDR2.UI API) | `api/Api` (port of ScriptHookRDR2DotNet V2's scripting_v3) | `api/Api/RDR2Coop.Api.csproj` |
| `RDR2Coop/RDR2Coop.dll` (the mod, .NET 9) | `src/Net`, `src/Mod` | `src/RDR2Coop.csproj` (target `net9.0`) |
| `RDR2Coop/runtime/` (the .NET 9 runtime, laid out as a dotnet install) | Microsoft's runtime pack (MIT; its licence files are in there) | `host/make-runtime.sh` |
| `shdn/scripts/RDR2Coop.dll` (the mod for ScriptHookRDR2DotNet, .NET Framework 4.8; enRage hosts) | `src/Net`, `src/Mod` | `build.sh` (mono csc) / `src/RDR2Coop.csproj` (target `net48`) |
| `RDR2-COOP.exe` (Windows settings, fresh install/repair and uninstall) | `tools/CharacterPicker` | `tools/CharacterPicker/RDR2-COOP.csproj` |
| `setup.py`, `server/relay.py`, `server/setup-server.sh` (installer and server downloads) | as is (Python / shell, not compiled) | - |

`api/` is a port of ScriptHookRDR2DotNet V2 by crosire and Halen84. Its zlib licence and attribution are in `api/LICENSE` and `api/NOTICE` and ship as `RDR2Coop/NOTICE.txt`. Both game installations require ScriptHookRDR2. [ScriptHookRDR2 by Alexander Blade](https://www.dev-c.com/rdr2/scripthookrdr2/)

## Publish a Windows release

1. Open **Actions → Prepare Windows release → Run workflow** and select `master`. Enter a new version such as `1.0.1` or `1.0.2`, plus an optional note for players.
2. Open the link in the run summary, click **Create pull request**, review the release notes and merge the release PR into `master` under the usual branch rules. The branch updates `VERSION`, the README badge and the [release notes](tools/release-notes/coop.md). The picker, both mod builds and the Windows package read the same version.
3. After the merged commit passes the Windows build and uninstall tests, download `RDR2-COOP.zip` and `SHA256SUMS.txt` from **Releases → the version you prepared** (older releases retain their original ZIP name). To check a download locally, place both files in the same folder and run `sha256sum -c SHA256SUMS.txt`.

If publication is interrupted, use **Re-run failed jobs** on the **Build Windows settings app** run for the release commit. It resumes the draft for that tag. Published assets are preserved. Maintainers can also push a `vX.Y.Z` tag matching the checked-in `VERSION` and release notes to use the same build and publish checks.

[Prepare Windows release](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/prepare-release.yml) · [GitHub Releases](https://github.com/Palanti-r/RDR2-COOP-MODE/releases)

## Upstream release tools

`./build.sh` produces the game files. The upstream release workflow also packages the installer, relay, and optional enRage patch. It requires the private enRage build and upstream signing key described in [tools/make-release.sh](tools/make-release.sh).

`tools/make-release.sh` builds the download zips in `release/upload`, and for the
in-game update (src/Mod/Updater.cs) signs the two mod builds with the release key
(`~/.config/rdr2-coop/release-signing.pem`, or `RELEASE_KEY=`) and writes `latest.txt`.
Put `RDR2Coop.dll` + `RDR2Coop.dll.sig` (the ScriptHookRDR2DotNet build; the name
must not change, every older install updates from it), `RDR2Coop.net9.dll` +
`RDR2Coop.net9.dll.sig` (the main build) and `latest.txt` on every GitHub release
with the zips: players' mods find the newest version through
`releases/latest/download/latest.txt`. The one-press update replaces only the mod
DLL; a release that changes the loader, Core, Api or the runtime says "download the
zip / run the installer again" in its release notes. Keep a backup of the key:
without it no release can be signed, and players would have to update by hand to a
mod built with a new key.

`SKIP_BUILD=1 tools/make-release.sh` packs whatever `dist/` holds (to test the zips).

## Tests

From the repository root on Linux or macOS, use these commands for the network, script host, relay, and room agent tests. The network tests call `python3` to start a local relay.

```sh
dotnet run --project tests/NetTests.csproj -c Release
dotnet run --project api/CoreTests/CoreTests.csproj -c Release
(cd server && python3 -m unittest test_relay)
(cd server/rooms && python3 -m unittest test_rooms_agent)
dotnet run --project server-csharp-tests/RDR2Coop.Server.Tests.csproj -c Release
(cd room-registry && go test -race ./...)
```

The full build runs the network tests under Mono and .NET 9, plus the script host and relay tests. Use the in-game steps above to verify the character swap itself.


The C# relay workflow also runs the network suite with the standalone binary
via `RDR2COOP_CSHARP_RELAY`; see [its test commands](server-csharp/README.md#tests).
Windows packaging, launcher resizing/help, and uninstall are checked in
[Windows CI](https://github.com/Palanti-r/RDR2-COOP-MODE/actions/workflows/build-settings.yml).
For a gameplay review, record the commit and active INI, use one host and one
guest, and check mission objective changes/late join, a teammate moving out of
radar range and back, a low fence climb, mounted aim/release and a disconnect.
Passing CI does not validate game-native behavior.
