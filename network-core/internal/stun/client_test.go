package stun

import (
	"encoding/binary"
	"net"
	"testing"
)

func TestParseXORMappedIPv4(t *testing.T) {
	tid := []byte("abcdefghijkl")
	msg := make([]byte, 32)
	binary.BigEndian.PutUint16(msg[:2], bindingSuccess)
	binary.BigEndian.PutUint16(msg[2:4], 12)
	binary.BigEndian.PutUint32(msg[4:8], magicCookie)
	copy(msg[8:20], tid)
	binary.BigEndian.PutUint16(msg[20:22], xorMappedAddress)
	binary.BigEndian.PutUint16(msg[22:24], 8)
	msg[25] = 0x01
	port := uint16(3478) ^ uint16(magicCookie>>16)
	binary.BigEndian.PutUint16(msg[26:28], port)
	ip := net.IPv4(203, 0, 113, 9).To4()
	var cookie [4]byte
	binary.BigEndian.PutUint32(cookie[:], magicCookie)
	for i := range ip {
		msg[28+i] = ip[i] ^ cookie[i]
	}
	got, err := parseBindingResponse(msg, tid)
	if err != nil {
		t.Fatal(err)
	}
	if got.Port != 3478 || !got.IP.Equal(net.IPv4(203, 0, 113, 9)) {
		t.Fatalf("unexpected mapped address: %v", got)
	}
}

func TestRejectsWrongTransaction(t *testing.T) {
	msg := make([]byte, 20)
	binary.BigEndian.PutUint16(msg[:2], bindingSuccess)
	binary.BigEndian.PutUint32(msg[4:8], magicCookie)
	if _, err := parseBindingResponse(msg, []byte("abcdefghijkl")); err == nil {
		t.Fatal("expected transaction mismatch")
	}
}
