# LegacyMP 0.9.1 — Network integration audit

Source basis: `launcher/`, `lua/` and `ui/` is the user's ILSpy export from `555.zip`. It is preserved as received; this is not claimed to be byte-for-byte original source.

## Confirmed launcher flow

`MainForm.LaunchMultiplayer(bool create)` currently:
1. Parses invites as `IPv4:port/ROOM` and validates nickname, password and player limit.
2. For a remote client, creates `UdpBridge(address, port)`. The bridge binds a random loopback UDP port and forwards datagrams to the configured remote endpoint.
3. Calls `Installer.Install(gamePath)` and writes `legacyMP.json` with `host=127.0.0.1`, the bridge/local port, room and gameplay tuning settings.
4. On host, starts `RelayServer.Start(port)`.
5. Starts BeamNG with loopback host/port, then retains the bridge for the session.

The current design is **central host relay**, not direct peer-to-peer gameplay transport. The host launcher is also the game packet relay.

## Confirmed Lua-facing API

`lua/ge/extensions/btNetwork.lua` exposes configure/connect/disconnect/status/peer listing, vehicle and traffic state, quick actions, markers, time-of-day, group teleport, spawn points and checkpoints. `Installer.Install` embeds and deploys gameplay modules and UI apps, then patches BeamNG `main.lua` to load `btNetwork` and `btGameplay`.

## Integration decisions

- Keep `MainForm` and `Installer` untouched during core development.
- Introduce a launcher-side network-session boundary first; later replace `UdpBridge` and `RelayServer` behind that boundary.
- Keep existing Lua function names as a compatibility facade for the first cutover.
- Do not use loopback as the remote peer address after virtual networking is enabled. Loopback remains only between BeamNG and a local launcher gateway if that gateway is intentionally retained.
- Lobby authorization must be checked before accepting gameplay packets. The host remains authoritative for room membership and player limits.
- Never install a default route; only the LegacyMP virtual subnet should be routed.

## Game packet framing

`internal/gamepacket` adds a compact, versioned binary envelope: magic `LMPG`, version, message kind, payload length, 128-bit session ID, sequence number, sender timestamp and bounded payload (1200 bytes).

It is a codec only. It is not yet a UDP socket, libp2p transport, Wintun adapter, congestion controller or end-to-end network feature.

## Encrypted UDP transport

The new core now has a separate encrypted UDP game-data path. It derives
per-direction AES-256-GCM keys from the already authenticated TLS 1.3 control
connection, exchanges UDP candidates over that stream, and attempts a short
hole-punch burst. RFC 5389 STUN can discover an external IPv4 UDP mapping.

This is not yet a replacement for `UdpBridge` or `RelayServer`: the launcher
must first establish its control TCP peer connection, and the new game data
path is not yet connected to BeamNG's Lua-facing API. DHT, bootstrap discovery,
relay fallback, and Wintun remain future milestones.
