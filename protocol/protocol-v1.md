# LegacyMP Protocol v1

Transport: UDP datagrams with UTF-8 JSON. Default port: `27015`.
Rooms accept 2 to 10 players. The relay forwards snapshots and does not simulate physics.

## Client to server

`HELLO`:

```json
{"type":"HELLO","version":1,"room":"TEST","nickname":"PlayerA","player_limit":2,"password":"","create":true}
```

`PING`, `STATE` and `LEAVE` retain the v1 packet names. `STATE.state` contains the vehicle model, optional `.pc` config, position, velocity, front/up vectors, controls, damage and available electrics states.
`HELLO.create:false` joins an existing room and returns `Room not found` when it has closed. An omitted `create` keeps the original create-or-join behavior.
Optional `STATE.state.colors` carries three RGBA palettes; `broken` carries up to 48 broken beam IDs for matching vehicle configurations.
Optional `STATE.state.convoyLeader` is a peer ID. Clients use it to display convoy membership; movement remains under player control.
Optional `STATE.state.ping` reports that player's current server round-trip time in milliseconds.
Optional `STATE.state.parked` reports a stationary vehicle with its parking brake applied.

The host may send `TRAFFIC_STATE` with `traffic_id`, `seq`, and a vehicle `state`, then `TRAFFIC_CLEAR` to remove its AI cars. A player may send `QUICK` with a code from 1 to 6.

Any player may send `MARKER` with a three-number `position` and a short `label` for a shared waypoint. Only the current `HOST` may send `TIME_OF_DAY` with a normalized `value.time` or `GROUP_TELEPORT` with `pose.position`, `pose.front`, and `pose.up` vectors.
The host may send `CHECKPOINT` with a three-number `position`. The server assigns an ID and broadcasts the current checkpoint. Any player may send `CHECKPOINT_HIT` with that ID. Repeated hits receive an acknowledgment and do not increase the hit count.
The host may send `SPAWN_POINT` with a pose. The relay saves it for late joiners.

## Server to client

`WELCOME`, `PEER_JOINED`, `PEER_LEFT`, `ROLE_CHANGED`, `PONG`, `PEER_STATE` and `ERROR`.
`TRAFFIC_STATE`, `TRAFFIC_CLEAR`, and `QUICK` are forwarded to other players in the room. Only the current `HOST` role may send traffic packets.
`MARKER`, `TIME_OF_DAY`, and `GROUP_TELEPORT` are forwarded to the other players in the room. The client expires a shared marker after 30 seconds. Relay authorization applies to host-only packets.
`WELCOME.checkpoint` carries the current checkpoint and reached player IDs for late joiners. `CHECKPOINT` and `CHECKPOINT_HIT` updates go to every player in the room, including the sender.
Each new checkpoint increments `stage`. `WELCOME.spawn_point` and `SPAWN_POINT` carry the host's shared spawn pose.

`WELCOME.role` and each player entry carry `HOST` or `PLAYER N`. When the host player leaves while the relay stays active, `ROLE_CHANGED` promotes another player. `WELCOME.max_players` reports the room limit. `PEER_STATE.player_id` identifies the player whose snapshot was forwarded.

The relay rejects stale sequence numbers and removes clients after 8 seconds without a packet. Development traffic should stay on a trusted LAN or VPN; authentication and encryption are not implemented.
