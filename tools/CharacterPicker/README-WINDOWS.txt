RDR2 Co-op - Windows copy-to-game package
=========================================
No separate setup executable is needed.

1. Close RDR2. Extract the ZIP to a temporary folder. Open its RDR2-Coop
   folder. Back up your game saves, existing co-op files and settings.
2. For a fresh install, copy dinput8.dll and ScriptHookRDR2.dll from this
   package's RDR2-Coop folder into the folder containing RDR2.exe. Keep a
   newer working ScriptHook installation when updating. For a different game
   version or a personal ZIP missing a DLL, check the author's downloads at
   https://www.dev-c.com/rdr2/scripthookrdr2/.
3. Copy RDR2Coop.asi, the complete RDR2Coop folder, and
   RDR2-COOP.exe plus its .exe.config beside RDR2.exe.
   For an update, back up and replace the old RDR2Coop runtime folder cleanly,
   retaining its backup subfolder. Copy scripts/RDR2Coop.ini only if it is
   missing. Keep your existing INI and RDR2Coop.character when updating.
   After a successful upgrade, close and remove the old
   RDR2CoopCharacterPicker.exe and RDR2CoopCharacterPicker.exe.config if present.
   Do not copy shdn/scripts into scripts: that is the alternative legacy mod.
   Disable any older co-op DLL in scripts and avoid running two co-op loaders.
   Review other ScriptHookRDR2DotNet/enRage mods before changing their loaders.
4. Open RDR2-COOP.exe in the game folder, choose Host or Guest
   and save. For playable NPC profiles, use Install character mods in the
   picker with LML Beta 11 (separate prerequisite unless embedded in a
   personal build). This is optional and not part of core setup.
5. Start Story Mode, load a save and press F10 twice.
   Allow RDR2 through Windows Firewall if hosting; configure UDP port
   forwarding if UPnP is unavailable (default 27460).

To uninstall, close RDR2, open RDR2-COOP.exe, click
Uninstall co-op and confirm the game folder. The installed picker removes
itself and reports the result. Story saves and backups are kept. Select the
shared-files box only if you also want to remove the matching ScriptHook,
ASI loader, LML and character companion files used by other mods.
Optional enRage patch and legacy loader files are not installed automatically.
See README-SETTINGS.txt and README-PLAYERS.txt for more information.
