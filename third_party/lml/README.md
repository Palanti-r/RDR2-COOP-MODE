# Lenny's Mod Loader Beta 11

The five files in this directory are the complete LML Beta 11 runtime
(`ModLoader/` layout) from the author's public download. The standard Windows
ZIP embeds them as `CoopLmlBeta11.zip`, so the settings app can install the
loader together with the `RDR2CoopPlayableCharacters` profiles instead of
requiring a separate download.

The builder checks each file's pinned SHA-256 value against
`tools/CharacterPicker/LmlInstaller.cs` and `tools/CharacterPicker/build-package.py`,
and the installer verifies the archive entries again before writing anything.

These third-party binaries are not covered by the project's GPL-3.0. Their
license permits personal, non-commercial use only and prohibits copying,
modifying, renting, selling, distributing or transferring any part of the
software without the copyright holder's permission; keep them out of any
commercial distribution. The loader is provided here solely so existing
non-commercial users get a working install; see the official Lenny's Mod
Loader page for the authoritative license and updates.