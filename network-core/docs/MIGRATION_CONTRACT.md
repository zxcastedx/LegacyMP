# Existing BeamNG-facing contract

The `lua/ge/extensions/btNetwork.lua` compatibility surface is used only to identify the gameplay-facing API. The new network implementation should replace its transport internals without forcing a simultaneous rewrite of the vehicle/gameplay modules.

## Existing public functions observed

- `configure(host, port, room, nick, playerLimit, password)`
- `connect()`, `disconnect()`, `reconnect()` (reconnect is owned by gameplay layer)
- `isConnected()`, `status(verbose)`, `getPeers()`, `getPeerDetails()`
- `sendState(state)`, `sendTrafficState(id, state)`
- `sendQuick(code)`, `sendMarker(position, label)`
- `sendTimeOfDay(value)`, `sendGroupTeleport(pose)`, `sendSpawnPoint(pose)`
- `sendCheckpoint(position)`, `sendCheckpointHit(id)`
- `takePeerStates()`, `getLastPeerState()`, `takeTimeOfDay()`, `takeGroupTeleport()`

## Migration rule

Preserve these functions initially as a compatibility facade. Replace only the implementation behind them after the new transport has passed two-machine tests. The old JSON message schema is not the long-term control-plane protocol; gameplay datagrams will get their own versioned schema and room-host authorization.

## First transport cutover

1. Launcher starts the Go core and waits for `networkReady=true` and `adapterReady=true`.
2. Launcher writes the assigned virtual endpoint and lobby token to a per-session config file with restrictive ACLs.
3. BeamNG Lua opens its game UDP socket to the host's virtual IPv4 address and configured game port.
4. Host-side room service authenticates the joining peer against the lobby membership before relaying gameplay datagrams.
5. Launcher shutdown stops the core and removes transient routes; no default route is installed.

Do not use a fixed `127.0.0.1` endpoint for remote peers. Loopback remains valid only for local diagnostics.
