package gamepacket

import (
	"bytes"
	"testing"
)

func TestRoundTrip(t *testing.T) {
	p := Packet{Kind: VehicleState, Sequence: 0x10203040, SentAtMS: 123456789, Payload: []byte(`{"position":[1,2,3]}`)}
	p.SessionID[0], p.SessionID[15] = 0xAA, 0x55
	wire, err := Encode(p)
	if err != nil {
		t.Fatal(err)
	}
	got, err := Decode(wire)
	if err != nil {
		t.Fatal(err)
	}
	if got.Kind != p.Kind || got.SessionID != p.SessionID || got.Sequence != p.Sequence || got.SentAtMS != p.SentAtMS || !bytes.Equal(got.Payload, p.Payload) {
		t.Fatalf("round-trip mismatch: %#v", got)
	}
	got.Payload[0] = 'x'
	if p.Payload[0] == 'x' {
		t.Fatal("decoder payload aliases input")
	}
}

func TestRejectMalformed(t *testing.T) {
	valid, _ := Encode(Packet{Kind: VehicleState})
	cases := [][]byte{valid[:10], append([]byte("NOPE"), valid[4:]...), append([]byte(nil), valid...)}
	cases[2][4] = 99
	for i, b := range cases {
		if _, err := Decode(b); err == nil {
			t.Fatalf("case %d unexpectedly accepted", i)
		}
	}
}

func TestRejectOversizeAndUnknownKind(t *testing.T) {
	if _, err := Encode(Packet{Kind: VehicleState, Payload: make([]byte, MaxPayload+1)}); err == nil {
		t.Fatal("oversize accepted")
	}
	if _, err := Encode(Packet{Kind: 255}); err == nil {
		t.Fatal("unknown kind accepted")
	}
}
