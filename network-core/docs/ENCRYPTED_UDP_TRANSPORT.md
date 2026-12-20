# Encrypted UDP game transport
- Added an AES-256-GCM datagram codec with TLS-exporter-derived directional keys.
- Added authenticated sequence numbers and a 64-packet anti-replay window.
- Added per-node UDP sockets and authenticated peer endpoint exchange.
- Added encrypted UDP hole-punch probes after endpoint exchange.
- Added an RFC 5389 STUN Binding client for public IPv4 UDP candidate discovery.
- Added `LM_DiscoverPublicUDP`, `LM_GetUDPAddress`, and `LM_SendGameDatagram` C ABI exports.
- Extended the C# wrapper with public UDP discovery and game datagram sending.
- Added localhost end-to-end UDP transport tests and STUN parser tests.

Limitations: no libp2p/DHT, no rendezvous/bootstrap, no TURN relay, no Wintun,
no arbitrary NAT traversal guarantee, and no integration into the recovered
WinForms game-session flow yet. The control TCP connection must already exist.
