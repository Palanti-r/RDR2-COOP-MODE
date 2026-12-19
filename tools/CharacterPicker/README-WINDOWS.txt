RDR2 Co-op - Windows copy-to-game package
=========================================
Close RDR2. For a fresh install, copy the contents of the RDR2-Coop folder
beside RDR2.exe. Start RDR2-COOP.exe to configure your connection. Back up
existing mods before copying any files.

Play with friends
-----------------
Use the same ZIP on each PC. Before launching the game, open RDR2-COOP.exe
and select Play together. Click the globe to change the launcher language.

1. Host: Create room > Copy invite. Send it privately to friends you trust.
2. Friend: Copy the invite, then click Paste invite and join.
3. When Connected appears, keep the launcher open. Host loads Story Mode
   first, then friends load their saves. Closing the host launcher ends play.

If asked for a reply, connect one friend at a time within two minutes.
Friend clicks Copy reply and sends it to host. Host copies the message,
clicks Have a reply? if shown, then Paste reply. Host clicks Copy reply
and sends it back. Friend copies it and clicks Paste reply.
Direct play shares your IP with peers. If it fails, try another host.

Updates from GitHub
-------------------
The new launcher downloads RDR2-COOP-Players.zip when available. Older
launchers can still fetch RDR2-COOP.zip with the legacy startup file.
After upgrading from v1.0.2, run Check for updates again in the new launcher
to fill missing LML files and guest profiles.
Close RDR2 and save settings. Click Check for updates in RDR2-COOP.exe.
For v1.0.1, first extract the new package and run the new launcher from
that folder. Select your game folder and confirm the update or repair.
The launcher downloads the latest stable ZIP, checks SHA-256, then closes.
It replaces changed standard co-op files and restores missing files.
Open RDR2-COOP.exe from the game folder after the completion message.
The updater keeps settings, characters, saves, shared loaders and other
mods. Previous binaries are under RDR2Coop/backup/update-*/previous.
For legacy or custom packages use the manual instructions below.
https://github.com/Palanti-r/RDR2-COOP-MODE/releases/latest

Manual installation
-------------------

1. Close RDR2. Extract the ZIP to a temporary folder. Open its RDR2-Coop
   folder. Back up your game saves, existing co-op files and settings.
2. For a fresh install, copy dinput8.dll and ScriptHookRDR2.dll from this
   package's RDR2-Coop folder into the folder containing RDR2.exe. Keep a
   newer working ScriptHook installation when updating. For a different game
   version or a personal ZIP missing a DLL, check the author's downloads at
   https://www.dev-c.com/rdr2/scripthookrdr2/.
3. For a fresh install, copy all files and folders inside RDR2-Coop
   beside RDR2.exe. The five LML files (vfs.asi, lml.ini, NLog.dll,
   ModManager.Core.dll and ModManager.NativeInterop.dll) belong there.
   Keep the lml/RDR2CoopPlayableCharacters folder intact. If you have
   other mods, back them up and keep your working LML and custom profiles.
   For an update, back up and replace the old RDR2Coop runtime folder cleanly,
   retaining its backup subfolder. Copy scripts/RDR2Coop.ini only if it is
   missing. Keep your existing INI and RDR2Coop.character when updating.
   Once the new launcher works, remove the old RDR2CoopCharacterPicker.exe
   and its .exe.config if present. The uninstaller recognizes both names.
   Do not copy shdn/scripts into scripts: that is the alternative legacy mod.
   Disable any older co-op DLL in scripts and avoid running two co-op loaders.
   Review other ScriptHookRDR2DotNet/enRage mods before changing their loaders.
4. For Play together follow the steps above and skip step 5. For a
   traditional server, open RDR2-COOP.exe, choose Connection > Host or Guest
   and save. Connection > Test connection checks UDP and protocol, not the
   room password. If any profile files are missing, copy them from
   the full package. Restart RDR2 after repairing the loader or profiles.
5. Start Story Mode, load a save and press F10 twice.
   Allow RDR2 through Windows Firewall if hosting; configure UDP port
   forwarding if UPnP is unavailable (default 27460).

Voice chat
Hold T to speak and release to mute. U opens text chat. Existing Chat=T
bindings move to U at runtime. Both keys are configurable in Key bindings.
The upper-right microphone badge shows LIVE, MUTED, CONNECTING, OFFLINE
or OFF. The badge uses a red background while transmitting. Open Session > Voice
chat to leave or rejoin. All players in the voice room hear each other.
Microphones beside names in the Session roster, F5 party list and overhead
nicknames light up red when audio arrives. A crossed mic means the player
is in voice and quiet. Players outside voice have no microphone icon.

Open Connection > Voice chat. Leave "Use game server for voice" checked
to follow the game server, including a VPS started with --mumble. Use
the same game password and game port. Test voice briefly joins
without a microphone. For the test, enter a game IP or DNS hostname.
Local mode starts Mumble with the built-in host. Allow mumble-server.exe
through the firewall and forward TCP 64738 when automatic mapping fails.
Keep the Voice port different from the game port. HostVoice=No disables
hosting voice. The Windows helper uses .NET Framework 4.8 and the server
requires the Microsoft Visual C++ x64 runtime. Both are common on game PCs.

For a separate Mumble 1.5 server, clear the checkbox and set its
IP or DNS name, port and voice password. Use a trusted TLS certificate and a
separate server per room. Remote clients join the default channel.


To uninstall, close RDR2, open RDR2-COOP.exe, click
Uninstall co-op and confirm the game folder. The installed picker removes
itself and reports the result. Story saves and backups are kept. Select the
shared-files box only if you also want to remove the matching ScriptHook,
ASI loader, LML and character companion files used by other mods.
Existing INI values are kept on updates; the new Net defaults apply to
fresh installs or missing keys. Optional enRage patch and legacy loader
files are not installed automatically.
See README-SETTINGS.txt and README-PLAYERS.txt for more information.
