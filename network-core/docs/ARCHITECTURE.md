# LegacyMP Network architecture — 0.9.1

## Control plane

The social package is independent from WinForms and depends only on the authenticated transport interface. It implements friend requests, friend acceptance/rejection, Presence leases and host-authoritative lobby operations.

Messages are accepted only from a peer already authenticated by the transport. Payload identity fields are checked against that authenticated peer ID. Presence is only stored for known friends and is bounded by a short lease. Lobby invitations are accepted only from friends. Join requests are checked against the current host lobby, friend roster and player capacity; the host explicitly approves a pending join.

The control manager persists accepted friends and pending inbound requests in a versioned JSON store under the user config directory. Writes are atomic (temporary file then rename). Presence, outgoing requests, and lobby state remain transient. This local persistence does not deliver messages while the recipient is offline; store-and-forward still requires reachable infrastructure.

## Transport

Direct TCP with mutual TLS 1.3 and Ed25519 identity binding. It is suitable for local testing and directly reachable endpoints, but not yet for arbitrary home NATs.

## Launcher boundary

The C ABI owns one transport node and one social manager inside the LegacyMP process. The C# wrapper exposes friend, Presence and lobby calls. The launcher must poll transport events so inbound messages are dispatched, then poll social events for UI updates.

## Durable local social state

`social.json` stores schema version 1, friends and pending inbound requests. The launcher can retrieve both collections as JSON. The store is local to one Windows user profile and is not cloud-synchronized.

## Not implemented

DHT/bootstrap discovery, NAT traversal, circuit relay, virtual adapter, virtual IP routing, game UDP transport, offline requests and durable social storage. The separate device identity is also pending; the lobby's `hostDeviceId` currently uses the user ID as a temporary compatibility value.

## Encrypted UDP game data plane

Each authenticated TLS 1.3 control connection derives directional game-datagram
keys from the TLS exporter. The keys are separated by sender LegacyMP ID, so
both directions use distinct AES-256-GCM keys. UDP frames carry a sequence
number in authenticated associated data; receivers enforce a 64-packet replay
window and reject modified frames. Gameplay payloads are capped at 1100 bytes
before encryption to leave room for the datagram header and AEAD tag.

Peers exchange a UDP candidate over the authenticated control stream. A short
burst of encrypted probes attempts UDP hole punching. An optional RFC 5389 STUN
Binding request can replace the local candidate with the observed public UDP
mapping. This is only a direct-path attempt: it does not provide peer discovery,
DHT, TURN relay, or guaranteed traversal through symmetric / restrictive NAT.
A control connection must already exist before candidates can be exchanged.
