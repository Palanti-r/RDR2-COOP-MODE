RDR2 Co-op - Windows copy-to-game package
=========================================
No separate setup executable is needed.

1. Close RDR2. Extract the ZIP to a temporary folder. Open its RDR2-Coop
   folder. Back up your game saves, existing co-op files and settings.
2. Install ScriptHookRDR2 if not already present: obtain a game-compatible
   version from https://www.dev-c.com/rdr2/scripthookrdr2/ and put its
   dinput8.dll and ScriptHookRDR2.dll beside RDR2.exe. The standard package includes both DLLs; personal packages may
   include different approved inputs or an original ScriptHook ZIP;
   use its bin files only when compatible. Do not overwrite a working hook
   with an older one.
3. Copy RDR2Coop.asi, the complete RDR2Coop folder, and
   RDR2CoopCharacterPicker.exe plus its .exe.config beside RDR2.exe.
   For an update, back up and replace the old RDR2Coop runtime folder cleanly,
   retaining its backup subfolder. Copy scripts/RDR2Coop.ini only if it is
   missing. Keep your existing INI and RDR2Coop.character when updating.
   Do not copy shdn/scripts into scripts: that is the alternative legacy mod.
   Disable any older co-op DLL in scripts and avoid running two co-op loaders.
   Review other ScriptHookRDR2DotNet/enRage mods before changing their loaders.
4. Open RDR2CoopCharacterPicker.exe in the game folder, choose Host or Guest
   and save. For playable NPC profiles, use Install character mods in the
   picker with LML Beta 11 (separate prerequisite unless embedded in a
   personal build). This is optional and not part of core setup.
5. Start Story Mode, load a save and press F10 twice.
   Allow RDR2 through Windows Firewall if hosting; configure UDP port
   forwarding if UPnP is unavailable (default 27460).

For uninstall, close the game and move RDR2Coop.asi out of the game folder.
Back up the RDR2Coop directory and scripts settings before removing the
remaining co-op files. Leave shared ScriptHook files and other mods intact.
Optional enRage patch and legacy loader files are not installed automatically.
See README-SETTINGS.txt and README-PLAYERS.txt for more information.
