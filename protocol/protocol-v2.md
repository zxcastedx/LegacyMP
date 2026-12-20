# LegacyMP Network control and game transport protocol v2

Product version: **0.9.1**. Wire protocol version: **2** (independent version axis).

## Control stream

- ALPN / stream identifier: `/legacymp/control/2.0.0`
- Transport: TCP protected by mutually authenticated TLS 1.3.
- Identity: Ed25519 key bound to the peer certificate.
- Framing: JSON envelope, maximum 64 KiB.

Envelope fields: `v`, `type`, optional `requestId`, `sentAt` (Unix seconds), optional `payload`.

Allowed message types in the current codec:

`friend.request`, `friend.accept`, `friend.reject`, `presence.announce`, `presence.query`, `lobby.advertise`, `lobby.invite`, `lobby.join.request`, `lobby.join.accept`, `lobby.join.reject`, `lobby.leave`, `ping`, `pong`, `transport.udp_endpoint`.

## Game datagrams

- Protocol identifier: `/legacymp/game/2.0.0`.
- Payload is protected with AES-256-GCM.
- Directional keys are derived from the authenticated TLS exporter.
- Sequence numbers are authenticated; receiver applies a replay window.
- Current application payload limit is 1100 bytes before encryption.

## Connectivity limitations

Current code supports an authenticated direct control connection, STUN IPv4 endpoint discovery, endpoint exchange, and a short UDP hole-punch attempt. DHT, bootstrap/rendezvous, relay fallback and Wintun are not implemented. Do not treat this as a production-ready public Internet VPN.
