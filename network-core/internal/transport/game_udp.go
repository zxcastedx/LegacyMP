package transport

import (
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"net"
	"time"

	"legacymp.network/internal/protocol"
	"legacymp.network/internal/stun"
)

var udpPunchMarker = []byte{0, 'L', 'M', 'P', 'P'}

// DiscoverPublicUDP asks an RFC 5389 STUN server for the public mapping of
// this node's UDP socket, then advertises that candidate to connected peers.
// A STUN result is only a candidate: symmetric NATs may require a relay.
func (n *Node) DiscoverPublicUDP(server string) (string, error) {
	remote, err := net.ResolveUDPAddr("udp4", server)
	if err != nil {
		return "", fmt.Errorf("resolve STUN server: %w", err)
	}
	request, transactionID, err := stun.NewBindingRequest()
	if err != nil {
		return "", err
	}
	key := hex.EncodeToString(transactionID)
	result := make(chan stunResult, 1)
	n.stunMu.Lock()
	n.stunWait[key] = stunPending{server: remote.String(), result: result}
	n.stunMu.Unlock()
	if _, err := n.udpConn.WriteToUDP(request, remote); err != nil {
		n.stunMu.Lock()
		delete(n.stunWait, key)
		n.stunMu.Unlock()
		return "", fmt.Errorf("send STUN request: %w", err)
	}
	var addr *net.UDPAddr
	select {
	case response := <-result:
		addr = response.address
		if response.err != nil {
			err = response.err
		}
	case <-time.After(3 * time.Second):
		err = errors.New("STUN request timed out")
	case <-n.closed:
		err = errors.New("network node closed")
	}
	n.stunMu.Lock()
	delete(n.stunWait, key)
	n.stunMu.Unlock()
	if err != nil {
		return "", err
	}
	n.mu.Lock()
	n.publicUDP = addr
	peers := make([]*peerConn, 0, len(n.peers))
	for _, p := range n.peers {
		peers = append(peers, p)
	}
	n.mu.Unlock()
	for _, p := range peers {
		if err := n.announceUDP(p); err != nil {
			n.emit(Event{Type: "peer.udp_error", PeerID: p.id, Error: err.Error()})
		}
	}
	return addr.String(), nil
}

func (n *Node) UDPAddress() string {
	n.mu.RLock()
	addr := n.publicUDP
	n.mu.RUnlock()
	if addr != nil {
		return addr.String()
	}
	if n.udpConn == nil {
		return ""
	}
	return n.udpConn.LocalAddr().String()
}

func (n *Node) udpCandidate(p *peerConn) (string, error) {
	n.mu.RLock()
	public := n.publicUDP
	n.mu.RUnlock()
	if public != nil {
		return public.String(), nil
	}
	local, ok := p.conn.LocalAddr().(*net.TCPAddr)
	if !ok || local.IP == nil {
		return "", errors.New("cannot determine local interface address")
	}
	udpLocal, ok := n.udpConn.LocalAddr().(*net.UDPAddr)
	if !ok {
		return "", errors.New("UDP socket has no local endpoint")
	}
	return (&net.UDPAddr{IP: local.IP, Port: udpLocal.Port}).String(), nil
}

func (n *Node) announceUDP(p *peerConn) error {
	address, err := n.udpCandidate(p)
	if err != nil {
		return err
	}
	payload, _ := json.Marshal(map[string]string{"address": address})
	return n.Send(p.id, protocol.Envelope{Version: protocol.Version, Type: "transport.udp_endpoint", SentAt: time.Now().Unix(), Payload: payload})
}

func (n *Node) punchUDP(p *peerConn) {
	p.udpMu.RLock()
	remote := p.remoteUDP
	p.udpMu.RUnlock()
	if remote == nil {
		return
	}
	for i := 0; i < 12; i++ {
		frame, err := p.sendDatagram.Seal(udpPunchMarker)
		if err == nil {
			_, _ = n.udpConn.WriteToUDP(frame, remote)
		}
		select {
		case <-n.closed:
			return
		case <-time.After(180 * time.Millisecond):
		}
	}
}

func (n *Node) udpReadLoop() {
	buf := make([]byte, 1500)
	for {
		nRead, remote, err := n.udpConn.ReadFromUDP(buf)
		if err != nil {
			select {
			case <-n.closed:
				return
			default:
				n.emit(Event{Type: "transport.udp_error", Error: err.Error()})
				return
			}
		}
		if n.handleSTUNDatagram(buf[:nRead], remote) {
			continue
		}
		n.mu.RLock()
		var peer *peerConn
		for _, candidate := range n.peers {
			candidate.udpMu.RLock()
			endpoint := candidate.remoteUDP
			candidate.udpMu.RUnlock()
			if endpoint != nil && endpoint.String() == remote.String() {
				peer = candidate
				break
			}
		}
		n.mu.RUnlock()
		if peer == nil {
			continue
		}
		plain, err := peer.recvDatagram.Open(buf[:nRead])
		if err != nil {
			n.emit(Event{Type: "peer.udp_rejected", PeerID: peer.id, Error: err.Error()})
			continue
		}
		if string(plain) == string(udpPunchMarker) {
			n.emit(Event{Type: "peer.udp_connected", PeerID: peer.id, Address: remote.String()})
			continue
		}
		n.emit(Event{Type: "peer.game_datagram", PeerID: peer.id, GameData: plain, Address: remote.String()})
	}
}

func (n *Node) handleSTUNDatagram(data []byte, remote *net.UDPAddr) bool {
	if len(data) < 20 || data[0] != 0x01 || data[1] != 0x01 {
		return false
	}
	key := fmt.Sprintf("%x", data[8:20])
	n.stunMu.Lock()
	pending, ok := n.stunWait[key]
	if ok {
		delete(n.stunWait, key)
	}
	n.stunMu.Unlock()
	if !ok {
		return true
	}
	if pending.server != remote.String() {
		pending.result <- stunResult{err: errors.New("STUN response came from an unexpected server")}
		return true
	}
	addr, err := stun.ParseBindingResponse(data, data[8:20])
	pending.result <- stunResult{address: addr, err: err}
	return true
}

// SendGameDatagram transmits one encrypted, replay-protected gameplay datagram.
// Payloads are intentionally kept below the usual path-MTU budget.
func (n *Node) SendGameDatagram(peerID string, payload []byte) error {
	if len(payload) == 0 || len(payload) > 1100 {
		return fmt.Errorf("game datagram payload must be 1..1100 bytes")
	}
	n.mu.RLock()
	p := n.peers[peerID]
	n.mu.RUnlock()
	if p == nil {
		return fmt.Errorf("peer %s is not connected", peerID)
	}
	p.udpMu.RLock()
	remote := p.remoteUDP
	p.udpMu.RUnlock()
	if remote == nil {
		return errors.New("peer UDP endpoint is not ready")
	}
	frame, err := p.sendDatagram.Seal(payload)
	if err != nil {
		return err
	}
	_, err = n.udpConn.WriteToUDP(frame, remote)
	return err
}
