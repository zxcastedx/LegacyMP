package transport

import (
	"crypto/ed25519"
	"crypto/rand"
	"crypto/sha256"
	"crypto/tls"
	"crypto/x509"
	"crypto/x509/pkix"
	"encoding/base32"
	"encoding/binary"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"math/big"
	"net"
	"strings"
	"sync"
	"time"

	"legacymp.network/internal/core"
	"legacymp.network/internal/protocol"
)

const maxFrame = protocol.MaxControlFrameBytes

// Node provides authenticated TLS control streams and encrypted UDP game datagrams.
// Peer discovery and relay fallback are separate layers and are not implemented here.
type Node struct {
	identity  *core.Identity
	mu        sync.RWMutex
	listener  net.Listener
	udpConn   *net.UDPConn
	publicUDP *net.UDPAddr
	stunMu    sync.Mutex
	stunWait  map[string]stunPending
	peers     map[string]*peerConn
	events    chan Event
	closed    chan struct{}
	closeOnce sync.Once
}

type Event struct {
	Type     string             `json:"type"`
	PeerID   string             `json:"peerId,omitempty"`
	Address  string             `json:"address,omitempty"`
	Message  *protocol.Envelope `json:"message,omitempty"`
	GameData []byte             `json:"gameData,omitempty"`
	Error    string             `json:"error,omitempty"`
}

type stunPending struct {
	server string
	result chan stunResult
}
type stunResult struct {
	address *net.UDPAddr
	err     error
}

type peerConn struct {
	id           string
	conn         *tls.Conn
	writeM       sync.Mutex
	udpMu        sync.RWMutex
	remoteUDP    *net.UDPAddr
	sendDatagram *secureDatagram
	recvDatagram *secureDatagram
}

func NewNode(identity *core.Identity) (*Node, error) {
	if err := core.ValidateIdentity(identity); err != nil {
		return nil, err
	}
	udp, err := net.ListenUDP("udp", &net.UDPAddr{IP: net.IPv4zero, Port: 0})
	if err != nil {
		return nil, fmt.Errorf("open game UDP socket: %w", err)
	}
	n := &Node{identity: identity, udpConn: udp, peers: make(map[string]*peerConn), stunWait: make(map[string]stunPending), events: make(chan Event, 256), closed: make(chan struct{})}
	go n.udpReadLoop()
	return n, nil
}

func (n *Node) Events() <-chan Event { return n.events }

func (n *Node) Listen(address string) (string, error) {
	select {
	case <-n.closed:
		return "", errors.New("transport is closed")
	default:
	}
	n.mu.Lock()
	defer n.mu.Unlock()
	if n.listener != nil {
		return n.listener.Addr().String(), nil
	}
	cert, err := makeCertificate(n.identity)
	if err != nil {
		return "", err
	}
	cfg := &tls.Config{Certificates: []tls.Certificate{cert}, ClientAuth: tls.RequireAnyClientCert, MinVersion: tls.VersionTLS13, NextProtos: []string{protocol.StreamProtocol}, VerifyPeerCertificate: verifyPeerCertificate}
	ln, err := tls.Listen("tcp", address, cfg)
	if err != nil {
		return "", fmt.Errorf("listen: %w", err)
	}
	n.listener = ln
	go n.acceptLoop(ln)
	n.emit(Event{Type: "transport.listening", Address: ln.Addr().String()})
	return ln.Addr().String(), nil
}

func (n *Node) Dial(address, expectedUserID string) error {
	select {
	case <-n.closed:
		return errors.New("transport is closed")
	default:
	}
	cert, err := makeCertificate(n.identity)
	if err != nil {
		return err
	}
	cfg := &tls.Config{Certificates: []tls.Certificate{cert}, InsecureSkipVerify: true, MinVersion: tls.VersionTLS13, NextProtos: []string{protocol.StreamProtocol}, VerifyPeerCertificate: func(rawCerts [][]byte, _ [][]*x509.Certificate) error {
		id, err := userIDFromCert(rawCerts)
		if err != nil {
			return err
		}
		if expectedUserID != "" && id != expectedUserID {
			return fmt.Errorf("peer identity mismatch: expected %s, got %s", expectedUserID, id)
		}
		return nil
	}}
	conn, err := tls.DialWithDialer(&net.Dialer{Timeout: 8 * time.Second}, "tcp", address, cfg)
	if err != nil {
		return fmt.Errorf("dial %s: %w", address, err)
	}
	return n.register(conn)
}

func (n *Node) acceptLoop(ln net.Listener) {
	for {
		conn, err := ln.Accept()
		if err != nil {
			select {
			case <-n.closed:
				return
			default:
			}
			n.emit(Event{Type: "transport.error", Error: err.Error()})
			continue
		}
		tc, ok := conn.(*tls.Conn)
		if !ok {
			conn.Close()
			continue
		}
		go func() {
			_ = tc.SetDeadline(time.Now().Add(10 * time.Second))
			if err := tc.Handshake(); err != nil {
				tc.Close()
				n.emit(Event{Type: "peer.rejected", Error: err.Error()})
				return
			}
			_ = tc.SetDeadline(time.Time{})
			if err := n.register(tc); err != nil {
				tc.Close()
				n.emit(Event{Type: "peer.rejected", Error: err.Error()})
			}
		}()
	}
}

func (n *Node) register(conn *tls.Conn) error {
	select {
	case <-n.closed:
		return errors.New("transport is closed")
	default:
	}
	state := conn.ConnectionState()
	if state.Version != tls.VersionTLS13 || state.NegotiatedProtocol != protocol.StreamProtocol {
		return errors.New("peer negotiated an unsupported transport")
	}
	raw := make([][]byte, 0, len(state.PeerCertificates))
	for _, cert := range state.PeerCertificates {
		raw = append(raw, cert.Raw)
	}
	id, err := userIDFromCert(raw)
	if err != nil {
		return err
	}
	if id == n.identity.UserID {
		return errors.New("refusing self-connection")
	}
	exporter, err := state.ExportKeyingMaterial("EXPORTER-LegacyMP-Game-v1", nil, 32)
	if err != nil {
		return fmt.Errorf("derive game transport key: %w", err)
	}
	localKey := sha256.Sum256(append(append([]byte(nil), exporter...), []byte("send:"+n.identity.UserID)...))
	remoteKey := sha256.Sum256(append(append([]byte(nil), exporter...), []byte("send:"+id)...))
	sendCipher, err := newSecureDatagram(localKey[:])
	if err != nil {
		return err
	}
	recvCipher, err := newSecureDatagram(remoteKey[:])
	if err != nil {
		return err
	}
	p := &peerConn{id: id, conn: conn, sendDatagram: sendCipher, recvDatagram: recvCipher}
	n.mu.Lock()
	if old := n.peers[id]; old != nil {
		n.mu.Unlock()
		conn.Close()
		return fmt.Errorf("peer %s is already connected", id)
	}
	n.peers[id] = p
	n.mu.Unlock()
	n.emit(Event{Type: "peer.connected", PeerID: id, Address: conn.RemoteAddr().String()})
	go n.readLoop(p)
	if err := n.announceUDP(p); err != nil {
		n.emit(Event{Type: "peer.udp_error", PeerID: id, Error: err.Error()})
	}
	return nil
}

func (n *Node) readLoop(p *peerConn) {
	defer func() {
		p.conn.Close()
		n.mu.Lock()
		if n.peers[p.id] == p {
			delete(n.peers, p.id)
		}
		n.mu.Unlock()
		n.emit(Event{Type: "peer.disconnected", PeerID: p.id})
	}()
	for {
		var header [4]byte
		if _, err := io.ReadFull(p.conn, header[:]); err != nil {
			return
		}
		size := binary.BigEndian.Uint32(header[:])
		if size == 0 || size > maxFrame {
			n.emit(Event{Type: "peer.protocol_error", PeerID: p.id, Error: "invalid frame size"})
			return
		}
		buf := make([]byte, int(size))
		if _, err := io.ReadFull(p.conn, buf); err != nil {
			return
		}
		msg, err := protocol.Decode(buf)
		if err != nil {
			n.emit(Event{Type: "peer.protocol_error", PeerID: p.id, Error: err.Error()})
			return
		}
		if msg.Type == "transport.udp_endpoint" {
			var payload struct {
				Address string `json:"address"`
			}
			if err := json.Unmarshal(msg.Payload, &payload); err != nil {
				n.emit(Event{Type: "peer.udp_error", PeerID: p.id, Error: "invalid UDP endpoint announcement"})
				continue
			}
			addr, err := net.ResolveUDPAddr("udp", payload.Address)
			if err != nil || addr.IP == nil || addr.Port < 1 {
				n.emit(Event{Type: "peer.udp_error", PeerID: p.id, Error: "invalid UDP endpoint"})
				continue
			}
			if tcpRemote, ok := p.conn.RemoteAddr().(*net.TCPAddr); ok && !tcpRemote.IP.Equal(addr.IP) {
				n.emit(Event{Type: "peer.udp_error", PeerID: p.id, Error: "UDP candidate IP does not match authenticated peer address"})
				continue
			}
			p.udpMu.Lock()
			p.remoteUDP = addr
			p.udpMu.Unlock()
			n.emit(Event{Type: "peer.udp_ready", PeerID: p.id, Address: addr.String()})
			go n.punchUDP(p)
			continue
		}
		n.emit(Event{Type: "peer.message", PeerID: p.id, Message: &msg})
	}
}

func (n *Node) Send(peerID string, msg protocol.Envelope) error {
	data, err := protocol.Encode(msg)
	if err != nil {
		return err
	}
	n.mu.RLock()
	p := n.peers[peerID]
	n.mu.RUnlock()
	if p == nil {
		return fmt.Errorf("peer %s is not connected", peerID)
	}
	p.writeM.Lock()
	defer p.writeM.Unlock()
	var header [4]byte
	binary.BigEndian.PutUint32(header[:], uint32(len(data)))
	if err := writeFull(p.conn, header[:]); err != nil {
		return err
	}
	return writeFull(p.conn, data)
}

func (n *Node) PeerCount() int { n.mu.RLock(); defer n.mu.RUnlock(); return len(n.peers) }

func (n *Node) Close() error {
	var closeErr error
	n.closeOnce.Do(func() {
		close(n.closed)
		n.mu.Lock()
		ln := n.listener
		peers := make([]*peerConn, 0, len(n.peers))
		for _, p := range n.peers {
			peers = append(peers, p)
		}
		n.mu.Unlock()
		if ln != nil {
			closeErr = ln.Close()
		}
		if n.udpConn != nil {
			_ = n.udpConn.Close()
		}
		for _, p := range peers {
			_ = p.conn.Close()
		}
	})
	return closeErr
}

func (n *Node) emit(e Event) {
	select {
	case n.events <- e:
	default:
	}
}

func makeCertificate(id *core.Identity) (tls.Certificate, error) {
	now := time.Now()
	template := &x509.Certificate{SerialNumber: new(big.Int).SetInt64(now.UnixNano()), Subject: pkix.Name{CommonName: id.UserID}, NotBefore: now.Add(-time.Minute), NotAfter: now.Add(24 * time.Hour), KeyUsage: x509.KeyUsageDigitalSignature, ExtKeyUsage: []x509.ExtKeyUsage{x509.ExtKeyUsageClientAuth, x509.ExtKeyUsageServerAuth}, BasicConstraintsValid: true}
	der, err := x509.CreateCertificate(rand.Reader, template, template, id.PublicKey, id.PrivateKey)
	if err != nil {
		return tls.Certificate{}, err
	}
	return tls.Certificate{Certificate: [][]byte{der}, PrivateKey: id.PrivateKey}, nil
}

func verifyPeerCertificate(rawCerts [][]byte, _ [][]*x509.Certificate) error {
	_, err := userIDFromCert(rawCerts)
	return err
}

func userIDFromCert(rawCerts [][]byte) (string, error) {
	if len(rawCerts) != 1 {
		return "", errors.New("expected one peer certificate")
	}
	cert, err := x509.ParseCertificate(rawCerts[0])
	if err != nil {
		return "", err
	}
	now := time.Now()
	if now.Before(cert.NotBefore) || now.After(cert.NotAfter) {
		return "", errors.New("peer certificate is outside its validity period")
	}
	pub, ok := cert.PublicKey.(ed25519.PublicKey)
	if !ok {
		return "", errors.New("peer certificate is not Ed25519")
	}
	sum := sha256.Sum256(pub)
	id := "LMP-" + strings.ToUpper(base32.StdEncoding.WithPadding(base32.NoPadding).EncodeToString(sum[:10]))
	if cert.Subject.CommonName != id {
		return "", errors.New("certificate identity does not match public key")
	}
	return id, nil
}

// ListenAddress returns the bound listener address, or an empty string.
func (n *Node) ListenAddress() string {
	n.mu.RLock()
	defer n.mu.RUnlock()
	if n.listener == nil {
		return ""
	}
	return n.listener.Addr().String()
}

func writeFull(w io.Writer, data []byte) error {
	for len(data) > 0 {
		n, err := w.Write(data)
		if err != nil {
			return err
		}
		if n == 0 {
			return io.ErrShortWrite
		}
		data = data[n:]
	}
	return nil
}
