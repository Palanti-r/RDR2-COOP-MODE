# RDR2 Co-op - agent notes

Repository: `Palanti-r/RDR2-COOP-MODE`, a per-release snapshot of the upstream
mod (`BigCheeseThe3st/rdr2-coop`, GPL-3). Read `README.md`, `BUILDING.md`,
`CONTRIBUTING.md` and `tools/release-notes/coop.md` before changing anything.

## Automatic Skill Selection

Before analyzing, modifying, or reviewing code, identify the task domain and load
the relevant skill using the skill tool.

- C++, graphics, physics, memory, engine/loader architecture (`host/`): `cpp-game-dev`.
- C#, .NET, game mods, ScriptHook, RDR2, native game integration: `csharp-game-mod-dev`.
- Multiplayer, UDP, replication, interpolation: the skill matching the implementation
  language (`src/Net` is C#, `server/relay.py` is Python).
- Mixed C++ and C# tasks: load both only when necessary. Do not ask the user which skill
  to use, and do not load unrelated ones.

## Mandatory rules

1. Load the relevant skill before implementing changes.
2. Read supporting references only when needed; inspect existing implementation before editing.
3. Build and test every modified component; run the real commands below, not a substitute.
4. Never invent game native functions or SDK APIs: use only what `api/` and
   `api/Compat/` actually expose.
5. Report actual test results and unresolved issues, and say which checks were
   game-only and therefore not run.

## How the code is wired

- `src/Net` = protocol and network logic, no game calls; anything testable goes there with a
  `Check(...)` test in `tests/NetTests.cs`. `src/Mod` = game-facing code, entry point
  `public class CoopScript : Script` in `src/Mod/CoopScript.cs`.
- Games and contests are added by registration, not branching: `Contests.Register(kind, make,
  setup, view)` and `Tables.Register(kind, make)` are called from `CoopScript`'s setup (`src/Mod/Contests.cs`,
  `src/Mod/Tables.cs`); some registrations are gated by a `[Games]` INI switch.
- One mod source set is compiled twice: `net48` for ScriptHookRDR2DotNet V2 and `net9.0`
  for the loader in `host/` (`RDR2Coop.asi`) against `api/` (a port of ScriptHookRDRNetAPI,
  zlib-licensed - keep `api/LICENSE`, `api/NOTICE`, and don't change it unless a needed
  native is missing). `host/`, `build.sh`, the updater and release signing need Linux + zig +
  mono and are normally off-limits.
- The relay exists twice and must agree with the client: `server/relay.py` and
  `server-csharp/`. `room-registry/` is Go; `list-server/`, `log-server/`, `bug-sync/`,
  `rooms-server/` are Cloudflare workers, not part of the mod build.

## Commands that work

    dotnet build src/RDR2Coop.csproj -c Release -f net9.0        # the mod
    dotnet build tools/CharacterPicker/RDR2CoopCharacterPicker.csproj -c Release
    dotnet run --project tests/NetTests.csproj -c Release

- A bare `dotnet build src/RDR2Coop.csproj` fails with hundreds of missing-type errors:
  the `net48` target needs `lib/ScriptHookRDRNetAPI.dll` (manual download, `lib/` is gitignored).
- `tests/NetTests.cs` runs the client suite over three relay backends and shells out to
  `python3 server/relay.py`; without a `python3` on PATH it aborts with "Relay failed to start
  on port NNNN" (Windows installs only `python`/`py`; GUIDE.md tells users to type `py`). The fix
  is a copy of `python.exe` named `python3.exe` on PATH - a `.cmd` shim is no good, the process
  launcher only tries `.com` and `.exe`. The third backend needs
  `dotnet publish server-csharp/RDR2Coop.Server.csproj -c Release -o <dir>` plus
  `RDR2COOP_CSHARP_RELAY=<dir>/RDR2Coop.Server` (that path resolves to
  `RDR2Coop.Server.exe` on Windows). With both in place the suite is 222 checks in ~2 minutes.
- Other suites: `dotnet run --project api/CoreTests/CoreTests.csproj -c Release`,
  `(cd server && python3 -m unittest test_relay)`,
  `dotnet run --project server-csharp-tests/RDR2Coop.Server.Tests.csproj -c Release`,
  `(cd room-registry && go vet ./... && go test -race ./...)`.
- CI parity for picker/network changes (`.github/workflows/build-settings.yml`):
  `python3 tools/test_windows_release.py`, `python3 tools/CharacterPicker/test_build_package.py`,
  then `python3 tools/CharacterPicker/build-package.py` and the Windows jobs
  `./tools/CharacterPicker/test-uninstall.ps1 -Package ./dist/RDR2-Coop-Settings.zip` (same for
  `test-package-icon.ps1`, `test-resize-paint.ps1`).
- CI path filters are narrow: changes to most `src/Mod` files trigger no workflow, so run
  NetTests locally. Game behaviour is never exercised by CI: verify in game as host and guest
  and quote what `scripts/RDR2Coop.log` showed.

## Constraints that break silently

- `src/RDR2Coop.csproj` sets `LangVersion` 7.3 and `TreatWarningsAsErrors`: no C# 8+ syntax,
  and a new warning fails the build.
- Wire compatibility is pinned: `RoomProbe.Version = 14` (asserted by NetTests, mirrored by
  `server/relay.py VERSION`), and clients reject other versions. The relay only forwards a
  fixed allow-list of packet types, so a new `PacketType` means `src/Net/Protocol.cs` write+read,
  both relays, and a version bump that cuts players out of existing rooms. Prefer a new
  `NoticeKind`, which older versions ignore by design.
- Root `RDR2Coop.ini` is the single settings source: it is embedded in the picker
  (`EmbeddedResource LogicalName=CoopSettings.ini`) and shipped as `dist/scripts/RDR2Coop.ini`.
  Picker tabs are INI sections via `Setting.FromTemplate` and `TabTitle` in
  `tools/CharacterPicker/Program.cs`; `[Coop]` keys listed in `Setting.ConnectionKeys` are
  hand-built on the Connection tab instead. A new setting needs its INI line, its `ini.Get(...)`
  parse in `src/Mod`, and it appears in the app automatically.
- Every picker page must set `HelpText` (`TabHelp`): `test-resize-paint.ps1` fails on a
  missing, stale or clipped tab help.
- `tools/CharacterPicker/Data/metapeds.ymt` is the only `-text` exception in `.gitattributes`;
  this clone has `core.autocrlf=true`, so worktree files can be CRLF while blobs stay LF -
  compare bytes before trusting a diff.
- `api/Compat/*/Forwards.cs` is generated: regenerate with `bash tools/gen-compat-forwards.sh`.
- Release notes live in `tools/release-notes/coop.md` under `## Unreleased`, and the version
  in `VERSION`; `tools/windows_release.py` raises if that section is missing. Publication goes
  through `prepare-release.yml`; keep `tools/make-release.sh` signing/update code untouched.
- Style: each file opens with a comment saying what it is for and why; player-facing text is
  prefixed "Co-op: "; log through `CoopScript.Log` in "what happened: why" wording, and every
  fix adds lines a tester can grep in `scripts\RDR2Coop.log`. No new dependencies, no second
  voice-chat system, no renames or file moves, no drive-by refactors.

## Branch etiquette

Work on a branch per piece of work and open a pull request into `master` (merged PRs are the
normal shape of this history). PR body: what was wrong, what the fix does, how it was tested in
game, and `Fixes #<n>`. Amend on the same branch when review asks for changes.
CONTRIBUTING.md's "Using an AI coding assistant" block describes contributing to upstream
`BigCheeseThe3st/rdr2-coop` instead (branch `main`, via a fork of that repo): check where `origin`
points and what its default branch is before pushing or naming a base.

`.opencode/` - the folder the skill names above come from - and the stray duplicate `README`
file are untracked in this clone: keep them out of repo commits unless the user asks
otherwise, and expect a fresh clone to have no such skills until they are added.
