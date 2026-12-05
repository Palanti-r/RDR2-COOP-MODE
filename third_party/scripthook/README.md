# ScriptHookRDR2 runtime

The standard Windows ZIP includes both `dinput8.dll` and `ScriptHookRDR2.dll`
from this directory at the root of `RDR2-Coop/`. Copy both beside `RDR2.exe`.
The builder checks their pinned SHA-256 values and verifies the packaged bytes.
If the game updates, check ScriptHook compatibility before launching.

These third-party binaries are not covered by the project's GPL-3.0.
Redistribution requires the copyright holder's permission.
See the [official ScriptHookRDR2 site](https://www.dev-c.com/rdr2/scripthookrdr2/).
