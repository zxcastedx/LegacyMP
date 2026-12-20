package protocol

import (
	"bytes"
	"encoding/json"
	"errors"
	"fmt"
	"io"
)

const MaxControlFrameBytes = 64 * 1024

var allowedTypes = map[string]bool{
	"friend.request":         true,
	"friend.accept":          true,
	"friend.reject":          true,
	"presence.announce":      true,
	"presence.query":         true,
	"lobby.advertise":        true,
	"lobby.invite":           true,
	"lobby.join.request":     true,
	"lobby.join.accept":      true,
	"lobby.join.reject":      true,
	"lobby.leave":            true,
	"ping":                   true,
	"pong":                   true,
	"transport.udp_endpoint": true,
}

func Encode(e Envelope) ([]byte, error) {
	if err := Validate(e); err != nil {
		return nil, err
	}
	b, err := json.Marshal(e)
	if err != nil {
		return nil, err
	}
	if len(b) > MaxControlFrameBytes {
		return nil, errors.New("control frame exceeds size limit")
	}
	return b, nil
}

func Decode(b []byte) (Envelope, error) {
	if len(b) == 0 {
		return Envelope{}, errors.New("empty control frame")
	}
	if len(b) > MaxControlFrameBytes {
		return Envelope{}, errors.New("control frame exceeds size limit")
	}
	dec := json.NewDecoder(bytes.NewReader(b))
	dec.DisallowUnknownFields()
	var e Envelope
	if err := dec.Decode(&e); err != nil {
		return Envelope{}, fmt.Errorf("decode control frame: %w", err)
	}
	var trailing any
	if err := dec.Decode(&trailing); err != io.EOF {
		if err == nil {
			return Envelope{}, errors.New("unexpected trailing JSON data")
		}
		return Envelope{}, fmt.Errorf("decode trailing data: %w", err)
	}
	if err := Validate(e); err != nil {
		return Envelope{}, err
	}
	return e, nil
}

func Validate(e Envelope) error {
	if e.Version != Version {
		return fmt.Errorf("unsupported protocol version %d", e.Version)
	}
	if !allowedTypes[e.Type] {
		return fmt.Errorf("unsupported message type %q", e.Type)
	}
	if e.SentAt <= 0 {
		return errors.New("sentAt must be a positive Unix timestamp")
	}
	return nil
}

func ValidateLobby(l LobbyAdvertisement) error {
	if l.LobbyID == "" || l.HostUserID == "" || l.HostDeviceID == "" {
		return errors.New("lobby and host identities are required")
	}
	if l.PlayerLimit < 2 || l.PlayerLimit > 32 {
		return errors.New("playerLimit must be in range 2..32")
	}
	if l.PlayerCount < 1 || l.PlayerCount > l.PlayerLimit {
		return errors.New("playerCount is outside lobby capacity")
	}
	if l.ProtocolVersion != Version {
		return errors.New("incompatible LegacyMP Network protocol")
	}
	if l.GameVersion == "" {
		return errors.New("gameVersion is required")
	}
	return nil
}
