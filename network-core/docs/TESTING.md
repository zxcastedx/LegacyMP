# LegacyMP Network test plan

Run from this directory:

```sh
go test ./...
go test -race ./...
go vet ./...
CGO_ENABLED=1 go build -buildmode=c-shared -o libLegacyMP.Network.so ./cmd/legacympdll
```

The social integration test creates two identities and two local TLS peers, then verifies friend request/acceptance, Presence delivery, lobby invitation, join request and host approval. This test proves the control flow over the current direct transport on one machine; it does not prove connectivity across NATs or the public internet.

For Windows x64, build the DLL on a Windows machine with Go, cgo and a compatible C compiler. Then compile the C# wrapper as part of the actual WinForms launcher and test with two Windows 10/11 x64 machines on different networks. The current Linux build does not verify the Windows DLL or Wintun behavior.


Social persistence regression tests verify: accepted friends and pending inbound requests must survive manager recreation. The C ABI exports `LM_GetFriendsJson` and `LM_GetPendingFriendRequestsJson`.

## Encrypted UDP checks

`go test ./internal/transport -count=1` includes a two-node localhost test that
establishes mutually authenticated TLS, exchanges UDP candidates, sends an
encrypted gameplay datagram, and verifies delivery. `datagram_test.go` covers
AEAD tamper rejection, replay rejection, and limited packet reordering.
`go test ./internal/stun -count=1` covers RFC 5389 XOR-MAPPED-ADDRESS parsing.
A public STUN query and traversal across real NATs require external network
access and must be tested on two separate networks; localhost tests do not
prove Internet NAT traversal.
