# Optional ASI loader

For authorized private use, place your copy of `dinput8.dll` in this directory.

Expected SHA-256:
`956fb3765572d00f6c08bcae11e9856a00a68107464a87b6ccc6c1ffed46b88a`.

If this repository is private and the file is present, GitHub Actions will also build
`RDR2-Coop-Settings-Local.zip` with the DLL at the game package root.
The standard public package and release workflow are unchanged.
`ScriptHookRDR2.dll` is still required separately.

Do not upload or redistribute the third-party binary without appropriate permission.
For a public repository, keep your own binary outside Git and use
`python3 tools/CharacterPicker/build-package.py --dinput8 /path/to/dinput8.dll`.
