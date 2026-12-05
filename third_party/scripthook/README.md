# ASI loader

The standard Windows package includes the repository's `dinput8.dll` at
`RDR2-Coop/dinput8.dll`. The builder verifies its pinned SHA-256 before building
and verifies the contents of the resulting ZIP. A game-compatible
`ScriptHookRDR2.dll` is still required separately.

This third-party binary is not licensed under the project's GPL-3.0 by virtue of
being included here. Ensure you have the copyright holder's permission before
redistributing it. See the [official ScriptHookRDR2 site](https://www.dev-c.com/rdr2/scripthookrdr2/).
