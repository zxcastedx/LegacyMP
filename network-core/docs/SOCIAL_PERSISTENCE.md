# Social data persistence
- Added versioned persistent local social store (`schemaVersion: 1`).
- Persists accepted friends and pending inbound friend requests.
- Uses atomic temp-file replacement; creates private directories/files where the OS honors Unix permission bits.
- Rejects malformed stores, unsupported schema versions, and invalid stored user IDs instead of silently overwriting them.
- Added `PendingRequests()` and JSON read APIs for friends and pending requests.
- Wired the C ABI to `%APPDATA%`/user config storage under `LegacyMP/Network/social.json`.
- Added restart-persistence regression tests.
- Regenerated the C header and Linux x64 shared library.

## Verification

- `go test ./...` — pass
- `go test -race ./...` — pass
- `go vet ./...` — pass
- Windows amd64 pure-Go package compile checks — pass (compile-only, not runtime tests)
- Linux amd64 c-shared build — pass

## Not claimed

No Windows DLL has been produced. No WinForms integration, libp2p, DHT, NAT traversal, relay, Wintun adapter, or game UDP tunnel has been tested or implemented in the current implementation.
