# Cloudflare Worker room directory

The upstream-compatible room directory advertises public co-op endpoints.
It is an HTTP(S) directory backed by a Durable Object, not a game relay,
NAT traversal service or test of UDP reachability. The mod combines
configured registries with LAN discovery; built-in hosts announce only to
their selected primary registry. The standalone relays use one registry URL.

This repository's default is `https://rdr2coop-rooms.beese.workers.dev`.
For a self-hosted alternative, see the [Go registry](../room-registry/README.md).
Keep the existing client defaults unless intentionally deploying a different
service. Users can add a base URL in **Room registries** without a mod rebuild.

From this directory, `npx wrangler dev` runs the Worker locally, normally
on port 8787. `npx wrangler deploy` publishes to the configured Cloudflare
account; review that target before deploying. Public hosts normally refresh
once a minute, and listings expire after about three minutes. The Worker
limits rooms per IPv4 address. A public listing exposes the room address,
not its password.

## Private invitations (operator setup)

The separate WebSocket route at `/v1/p2p/<room digest>` pairs one host and up to three guests. Deploy the updated Worker from this directory with `npx wrangler deploy` in the owning Cloudflare account. Keep both migrations in wrangler.jsonc, including v2 for PAIRING. Test with two Windows PCs before advertising automatic pairing. Until deployment, players can exchange encrypted replies manually.

The service sees source addresses, a digest and encrypted messages. It does not publish private rooms or carry game or voice data. Clients use Google STUN for address discovery. For another Worker, set `RDR2COOP_SIGNAL_URL` to its wss:// origin before opening the launcher, or set it to `manual` for clipboard pairing. For restrictive networks, operators can supply a TURN service via `RDR2COOP_TURN_URL`, `RDR2COOP_TURN_USER` and `RDR2COOP_TURN_PASSWORD` on both PCs. Use temporary credentials. No TURN service is bundled.
