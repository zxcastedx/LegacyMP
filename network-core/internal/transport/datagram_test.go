package transport

import (
	"bytes"
	"testing"
)

func TestSecureDatagramRoundTripAndReplayProtection(t *testing.T) {
	key := bytes.Repeat([]byte{0x42}, 32)
	sender, err := newSecureDatagram(key)
	if err != nil {
		t.Fatal(err)
	}
	receiver, err := newSecureDatagram(key)
	if err != nil {
		t.Fatal(err)
	}
	payload := []byte("vehicle-state:sample")
	frame, err := sender.Seal(payload)
	if err != nil {
		t.Fatal(err)
	}
	got, err := receiver.Open(frame)
	if err != nil {
		t.Fatal(err)
	}
	if !bytes.Equal(got, payload) {
		t.Fatalf("payload mismatch: %q", got)
	}
	if _, err := receiver.Open(frame); err == nil {
		t.Fatal("expected replay rejection")
	}
}

func TestSecureDatagramRejectsTampering(t *testing.T) {
	key := bytes.Repeat([]byte{0x17}, 32)
	sender, _ := newSecureDatagram(key)
	receiver, _ := newSecureDatagram(key)
	frame, err := sender.Seal([]byte("state"))
	if err != nil {
		t.Fatal(err)
	}
	frame[len(frame)-1] ^= 0x80
	if _, err := receiver.Open(frame); err == nil {
		t.Fatal("expected authentication failure")
	}
}

func TestSecureDatagramAllowsLimitedReordering(t *testing.T) {
	key := bytes.Repeat([]byte{0x33}, 32)
	sender, _ := newSecureDatagram(key)
	receiver, _ := newSecureDatagram(key)
	f1, _ := sender.Seal([]byte("one"))
	f2, _ := sender.Seal([]byte("two"))
	if _, err := receiver.Open(f2); err != nil {
		t.Fatal(err)
	}
	if _, err := receiver.Open(f1); err != nil {
		t.Fatalf("out-of-order packet rejected: %v", err)
	}
}
