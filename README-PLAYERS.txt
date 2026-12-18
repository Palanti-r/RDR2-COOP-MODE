RDR2 CO-OP MODE | Player quick start
====================================
Unofficial Story Mode co-op for a host and up to three friends. Use separate
backup saves. Do not use the mod in Red Dead Online.

INSTALL OR UPDATE ON WINDOWS
  Download RDR2-COOP-Players.zip from new releases. Use RDR2-COOP.zip
  for older releases or GitHub Actions builds. Recent
  fixes may be available only under Artifacts on a successful Windows build.
  Close RDR2, back up your saves and extract the whole ZIP outside the game.

  Fresh install: copy everything inside RDR2-Coop beside RDR2.exe.
  Already have mods? Back them up and keep existing working loaders,
  custom profiles and settings when copying the files.
  The launcher requires .NET Framework 4.8; the standard game loader brings
  its own .NET 9 runtime. Verify ScriptHookRDR2 supports your game build.

  Updating: follow README-WINDOWS.txt. Keep your active INI, character selection, backups and
  any newer working ScriptHook files. Use Check for updates in the launcher
  for stable versions. For removal, close the game and use the Uninstall
  co-op action; leave the shared-files removal checkbox unchecked if you use other mods.

HOST OR JOIN
  Test connection and Test voice are available on every launcher tab.
  To run the server outside the game, choose Local server in Connection,
  click Save and start and keep the launcher running. The VPS server tab
  controls an existing Linux installation through Windows OpenSSH.

  In the installed launcher open Connection, choose Host or Guest, and save
  settings. The usual UDP port is 27460. All players should use the same
  build; any dedicated relay must speak protocol 14.

  Load a Story Mode save and press F10 twice within three seconds. Host:
  choose Host here. Guest: open Games and choose a room, or enter its address
  in Connection. A lock means the room advertises password protection. A
  Connection test checks a UDP reply and compatibility, not the password.

  LAN: use discovery or the host's local address. Internet: allow the relay
  UDP port, forward it as needed or use a reachable dedicated relay. A public
  registry listing only publishes your endpoint; it does not make it reachable.
  With a dedicated relay, every player including the story host connects as
  a client (RunServer=No). Keep the INI private; it can contain passwords.

IN GAME
  The host leads the story as Arthur. Guests can choose supported models in
  F10 twice > Character when on foot in safe free roam. The ZIP includes all
  22 NPC guest profiles in lml/RDR2CoopPlayableCharacters. Fresh installs
  copy them together with Lenny's Mod Loader Beta 11. Check that vfs.asi
  sits beside RDR2.exe. Outfit,
  haircut, bathing and cutscene compatibility varies by model and mission.

  Guests can see the host's cached objective text when available. This is
  separate from mission parties, shared mission-start markers, and native
  mission prompts. On recent development builds, distant co-op markers can
  appear on the radar edge. Mounted aim and partner movement use native
  animation tasks and are best-effort.

  F1 hold: emotes. F2: satchel. F3: money. F4: nicknames. F5: party list.
  F7: revive. F9: spectate while down/dead when enabled. F10: co-op status
  (twice for menu). F11: enRage nemeses when supported. F12: scoreboard.
  Hold T: voice. U: text chat. F6 unassigned; F8 legacy console.
  For ammo transfers, both players need the update. Open F2 > Ammo and
  offer 1–5 rounds or arrows to a nearby partner. Accept or decline in Session.

NETWORK DEFAULTS AND LOGS
  The current development profile is SendHz=60, WorldHz=20, SmoothingMs=90,
  RetaskMs=75 and VehicleMode=glide under [Net]. Existing explicit values
  survive an update. These are pacing targets; real rates depend on FPS and
  connection quality. Published older builds may have different defaults.

  Open F10 twice > Session > Connection details for relay ping and recent events.
  Press Enter there to save a report beside the game. The Windows
  Diagnostics tab shows installation status and local connection logs.
  When reporting a problem, include build, host/guest role, LAN or relay,
  what you did, and only the relevant log lines with private details removed.

MORE HELP
  https://github.com/Palanti-r/RDR2-COOP-MODE/blob/master/GUIDE.md
  https://github.com/Palanti-r/RDR2-COOP-MODE/issues
