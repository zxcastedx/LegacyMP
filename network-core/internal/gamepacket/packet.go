// Package gamepacket defines the versioned gameplay datagram envelope used by
// LegacyMP's data plane. It deliberately contains no socket or routing code.
package gamepacket

import (
	"encoding/binary"
	"errors"
	"fmt"
)

const (
	Magic            = "LMPG"
	Version     byte = 1
	HeaderSize       = 36
	MaxPayload       = 1200
	MaxDatagram      = HeaderSize + MaxPayload
)

const (
	VehicleState byte = iota + 1
	TrafficState
	QuickAction
	Marker
	TimeOfDay
	GroupTeleport
	SpawnPoint
	Checkpoint
	CheckpointHit
	TrafficClear
)

type Packet struct {
	Kind      byte
	SessionID [16]byte
	Sequence  uint32
	SentAtMS  uint64
	Payload   []byte
}

func (p Packet) Validate() error {
	if p.Kind < VehicleState || p.Kind > TrafficClear {
		return fmt.Errorf("unsupported gameplay packet kind %d", p.Kind)
	}
	if len(p.Payload) > MaxPayload {
		return fmt.Errorf("payload too large: %d > %d", len(p.Payload), MaxPayload)
	}
	return nil
}

func Encode(p Packet) ([]byte, error) {
	if err := p.Validate(); err != nil {
		return nil, err
	}
	out := make([]byte, HeaderSize+len(p.Payload))
	copy(out[0:4], Magic)
	out[4] = Version
	out[5] = p.Kind
	binary.BigEndian.PutUint16(out[6:8], uint16(len(p.Payload)))
	copy(out[8:24], p.SessionID[:])
	binary.BigEndian.PutUint32(out[24:28], p.Sequence)
	binary.BigEndian.PutUint64(out[28:36], p.SentAtMS)
	copy(out[HeaderSize:], p.Payload)
	return out, nil
}

func Decode(data []byte) (Packet, error) {
	var p Packet
	if len(data) < HeaderSize {
		return p, errors.New("truncated gameplay header")
	}
	if string(data[:4]) != Magic {
		return p, errors.New("invalid gameplay magic")
	}
	if data[4] != Version {
		return p, fmt.Errorf("unsupported gameplay version %d", data[4])
	}
	payloadLen := int(binary.BigEndian.Uint16(data[6:8]))
	if payloadLen > MaxPayload {
		return p, errors.New("gameplay payload exceeds limit")
	}
	if len(data) != HeaderSize+payloadLen {
		return p, errors.New("gameplay frame length mismatch")
	}
	p.Kind = data[5]
	copy(p.SessionID[:], data[8:24])
	p.Sequence = binary.BigEndian.Uint32(data[24:28])
	p.SentAtMS = binary.BigEndian.Uint64(data[28:36])
	p.Payload = append([]byte(nil), data[HeaderSize:]...)
	if err := p.Validate(); err != nil {
		return Packet{}, err
	}
	return p, nil
}
