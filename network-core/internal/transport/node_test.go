package transport

import (
	"encoding/binary"
	"encoding/json"
	"net"
	"testing"
	"time"

	"legacymp.network/internal/core"
	"legacymp.network/internal/protocol"
)

func waitEvent(t *testing.T, ch <-chan Event, kind string) Event {
	t.Helper()
	deadline := time.After(4 * time.Second)
	for {
		select {
		case e := <-ch:
			if e.Type == kind {
				return e
			}
		case <-deadline:
			t.Fatalf("timed out waiting for %s", kind)
		}
	}
}

func TestMutualTLSDirectPeerAndMessage(t *testing.T) {
	aID, err := core.NewIdentity()
	if err != nil {
		t.Fatal(err)
	}
	bID, err := core.NewIdentity()
	if err != nil {
		t.Fatal(err)
	}
	a, err := NewNode(aID)
	if err != nil {
		t.Fatal(err)
	}
	defer a.Close()
	b, err := NewNode(bID)
	if err != nil {
		t.Fatal(err)
	}
	defer b.Close()
	addr, err := a.Listen("127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	if err := b.Dial(addr, aID.UserID); err != nil {
		t.Fatal(err)
	}
	waitEvent(t, a.Events(), "peer.connected")
	waitEvent(t, b.Events(), "peer.connected")
	payload, _ := json.Marshal(map[string]string{"nonce": "test"})
	msg := protocol.Envelope{Version: protocol.Version, Type: "ping", SentAt: time.Now().Unix(), Payload: payload}
	if err := b.Send(aID.UserID, msg); err != nil {
		t.Fatal(err)
	}
	e := waitEvent(t, a.Events(), "peer.message")
	if e.PeerID != bID.UserID || e.Message == nil || e.Message.Type != "ping" {
		t.Fatalf("unexpected message event: %#v", e)
	}
	if a.PeerCount() != 1 || b.PeerCount() != 1 {
		t.Fatalf("peer counts: a=%d b=%d", a.PeerCount(), b.PeerCount())
	}
}

func TestRejectsWrongExpectedIdentity(t *testing.T) {
	aID, _ := core.NewIdentity()
	bID, _ := core.NewIdentity()
	a, _ := NewNode(aID)
	defer a.Close()
	b, _ := NewNode(bID)
	defer b.Close()
	addr, err := a.Listen("127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	if err := b.Dial(addr, "LMP-THIS-IS-NOT-THE-HOST"); err == nil {
		t.Fatal("expected identity mismatch")
	}
}

func TestEncryptedUDPGameDatagramOverAuthenticatedPeer(t *testing.T) {
	aID, err := core.NewIdentity()
	if err != nil {
		t.Fatal(err)
	}
	bID, err := core.NewIdentity()
	if err != nil {
		t.Fatal(err)
	}
	a, err := NewNode(aID)
	if err != nil {
		t.Fatal(err)
	}
	defer a.Close()
	b, err := NewNode(bID)
	if err != nil {
		t.Fatal(err)
	}
	defer b.Close()
	addr, err := a.Listen("127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	if err := b.Dial(addr, aID.UserID); err != nil {
		t.Fatal(err)
	}
	waitEvent(t, a.Events(), "peer.connected")
	waitEvent(t, b.Events(), "peer.connected")
	waitEvent(t, a.Events(), "peer.udp_ready")
	waitEvent(t, b.Events(), "peer.udp_ready")
	payload := []byte("legacymp-game-state")
	deadline := time.Now().Add(3 * time.Second)
	for {
		err = b.SendGameDatagram(aID.UserID, payload)
		if err == nil {
			break
		}
		if time.Now().After(deadline) {
			t.Fatalf("UDP endpoint did not become ready: %v", err)
		}
		time.Sleep(20 * time.Millisecond)
	}
	for {
		select {
		case event := <-a.Events():
			if event.Type == "peer.game_datagram" {
				if event.PeerID != bID.UserID || string(event.GameData) != string(payload) {
					t.Fatalf("unexpected game datagram: %#v", event)
				}
				return
			}
		case <-time.After(3 * time.Second):
			t.Fatal("timed out waiting for encrypted UDP datagram")
		}
	}
}

func TestSTUNUsesNodesBoundGameSocket(t *testing.T) {
	identity, err := core.NewIdentity()
	if err != nil {
		t.Fatal(err)
	}
	node, err := NewNode(identity)
	if err != nil {
		t.Fatal(err)
	}
	defer node.Close()
	server, err := net.ListenUDP("udp4", &net.UDPAddr{IP: net.IPv4(127, 0, 0, 1), Port: 0})
	if err != nil {
		t.Fatal(err)
	}
	defer server.Close()
	go func() {
		request := make([]byte, 1500)
		n, source, readErr := server.ReadFromUDP(request)
		if readErr != nil || n < 20 {
			return
		}
		response := make([]byte, 32)
		binary.BigEndian.PutUint16(response[:2], 0x0101)
		binary.BigEndian.PutUint16(response[2:4], 12)
		binary.BigEndian.PutUint32(response[4:8], 0x2112A442)
		copy(response[8:20], request[8:20])
		binary.BigEndian.PutUint16(response[20:22], 0x0020)
		binary.BigEndian.PutUint16(response[22:24], 8)
		response[25] = 0x01
		port := uint16(source.Port) ^ uint16(0x2112A442>>16)
		binary.BigEndian.PutUint16(response[26:28], port)
		ip := source.IP.To4()
		var cookie [4]byte
		binary.BigEndian.PutUint32(cookie[:], 0x2112A442)
		for i := 0; i < 4; i++ {
			response[28+i] = ip[i] ^ cookie[i]
		}
		_, _ = server.WriteToUDP(response, source)
	}()
	address, err := node.DiscoverPublicUDP(server.LocalAddr().String())
	if err != nil {
		t.Fatal(err)
	}
	if address == "" || node.UDPAddress() != address {
		t.Fatalf("STUN endpoint not retained: result=%q node=%q", address, node.UDPAddress())
	}
}
