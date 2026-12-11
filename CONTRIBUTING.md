# Contributing to RDR2 CO-OP MODE

Work from this fork's `master`. Keep each change on a focused branch and open
a pull request against `Palanti-r/RDR2-COOP-MODE:master`. Do not push directly
to the base branch. Report fork-specific issues in [this repository](https://github.com/Palanti-r/RDR2-COOP-MODE/issues).
The upstream project has its own maintainers and procedures.

## Where changes belong

| Area | Source and entry point |
| --- | --- |
| Game-native tasks, UI, movement and mission mirroring | `src/Mod/` |
| Wire format, relay, snapshot and gameplay policies that can be unit tested | `src/Net/`, `tests/NetTests.cs` |
| Script host and API compatibility | `host/`, `api/` |
| Windows settings, installer and packaging | `tools/CharacterPicker/` |
| Dedicated relay backends | `server/` (Python), `server-csharp/` (.NET 9) |
| HTTP room directories | `list-server/` (Worker), `room-registry/` (Go) |

Read [BUILDING.md](BUILDING.md) for toolchains and test commands, and
[GUIDE.md](GUIDE.md) for the corresponding player workflow. When changing a
default, check the shipped INI, fallback code, the launcher and tests for the
same setting. Keep compatibility explicit: protocol 14 is shared by the game
and supported relays. Keep game calls out of pure network tests.

## How to show a fix works

- Name the problem, what changed and any compatibility impact in the PR.
- Run the tests relevant to the files changed. For network logic start with
  `dotnet run --project tests/NetTests.csproj -c Release` at the repo root.
- For game behavior, state whether it was tested with an actual host and
  guest. Record build, role, relevant settings and reproduction steps. Mark
  untested native behavior explicitly and remove private data from logs.
- Update the player guide and bundled help when user-visible steps change.
  Add release-worthy changes under **Unreleased** in
  [tools/release-notes/coop.md](tools/release-notes/coop.md). Published notes
  describe the version that shipped; don't rewrite them as current defaults.

The fork is distributed under [GPL-3.0](LICENSE). Keep [attribution](NOTICE)
and review third-party licenses before redistributing assets.
