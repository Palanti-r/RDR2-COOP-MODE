# Native lobby developer preview

The regular build includes the Connection tabs and the Go transport. Provider executables require separately licensed SDKs and your own registered product. No platform IDs, credentials or SDK binaries are bundled. Do not copy game DLLs or use the base game's App ID. This is a developer build pending SDK compilation and two-account testing.

## Windows x64 setup

1. Build or extract the player package. Install Visual Studio C++ tools and CMake. Set the SDK roots below to the folder containing Steam's public directory and Epic's Include directory. Omit the option for an unused provider.
2. Run from the repository root in PowerShell, changing the install prefix to the directory containing RDR2-COOP.exe.

```powershell
cmake -S platform -B build/platform -A x64 -DSTEAM_SDK=C:/SDK/steam/sdk -DEOS_SDK=C:/SDK/EOS/SDK
cmake --build build/platform --config Release
cmake --install build/platform --config Release --prefix C:/Games/CoopTest
```

3. Configure the developer environment before launching the settings app.

- [Steamworks](https://partner.steamgames.com/doc/sdk/api) requires a mod App ID licensed to both testers. Set RDR2COOP_STEAM_APP_ID. During local development only, put that same ID in steam_appid.txt next to SteamLobby.exe. Start the Steam client and sign in first. The helper uses that session. Never ship the development text file.
- [Epic](https://dev.epicgames.com/docs/epic-online-services/accounts-and-social/eos-epic-account-services/getting-started) requires a product, sandbox, deployment, linked Epic Account Services app with Basic Profile and Friends List permissions and a game client policy permitting Connect and Lobbies. Give testers access. Supply RDR2COOP_EOS_PRODUCT_ID, RDR2COOP_EOS_SANDBOX_ID, RDR2COOP_EOS_DEPLOYMENT_ID, RDR2COOP_EOS_CLIENT_ID and RDR2COOP_EOS_CLIENT_SECRET through the local development environment. Use a least-privilege game client only. Never commit credentials or distribute privileged server keys. Sign in through the Epic account portal. First login creates a product user if needed.
- Signaling uses wss://192.144.12.248/v1/p2p/ with a per-room suffix. Set RDR2COOP_SIGNAL_URL to override the WSS origin. The listener must accept WebSocket upgrades and have a valid certificate. Direct WebRTC may expose IPs to peers. For restrictive NAT configure RDR2COOP_TURN_URL, RDR2COOP_TURN_USER and RDR2COOP_TURN_PASSWORD with temporary credentials on both ends. Platform lobbies do not supply a game traffic relay.

## Before release

Test each provider with two licensed accounts on separate networks. Keep both launchers open before sending invitations. Check sign-in cancellation, friend names, lobby creation, incoming invitation refresh, guest acceptance, game and voice traffic, disconnection, temporary ticket removal and unchanged Direct IP settings. Repeat with restrictive NAT and TURN. The room supports one host and three guests. Only invite trusted friends. Epic shares the session key as a host member attribute in an invite-only lobby. Steam sends it via lobby chat. Restart the lobby to rotate access. These helpers are installed separately, so remove their executables and supporting DLLs manually when removing a developer build.
