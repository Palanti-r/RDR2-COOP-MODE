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
