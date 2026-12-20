package protocol

import (
	"encoding/json"
	"testing"
)

func TestEnvelopeRoundTrip(t *testing.T) {
	in := Envelope{Version: Version, Type: "ping", SentAt: 1700000000, Payload: json.RawMessage(`{"nonce":"abc"}`)}
	b, err := Encode(in)
	if err != nil {
		t.Fatal(err)
	}
	out, err := Decode(b)
	if err != nil {
		t.Fatal(err)
	}
	if out.Type != in.Type || out.Version != in.Version {
		t.Fatalf("round trip mismatch: %#v", out)
	}
}

func TestRejectsUnknownVersionAndMessage(t *testing.T) {
	if err := Validate(Envelope{Version: 1, Type: "ping", SentAt: 1}); err == nil {
		t.Fatal("expected version rejection")
	}
	if err := Validate(Envelope{Version: Version, Type: "execute", SentAt: 1}); err == nil {
		t.Fatal("expected type rejection")
	}
}

func TestLobbyValidation(t *testing.T) {
	good := LobbyAdvertisement{LobbyID: "room-1", HostUserID: "LMP-ABC", HostDeviceID: "device-1", GameVersion: "0.14.0.5.7782", ProtocolVersion: Version, PlayerCount: 1, PlayerLimit: 10}
	if err := ValidateLobby(good); err != nil {
		t.Fatal(err)
	}
	good.PlayerCount = 11
	if err := ValidateLobby(good); err == nil {
		t.Fatal("expected capacity rejection")
	}
}

func TestDecodeRejectsTrailingJSON(t *testing.T) {
	input := []byte(`{"v":2,"type":"ping","sentAt":1700000000} {"v":2,"type":"pong","sentAt":1700000000}`)
	if _, err := Decode(input); err == nil {
		t.Fatal("expected trailing JSON rejection")
	}
}

func TestDecodeRejectsUnknownEnvelopeField(t *testing.T) {
	input := []byte(`{"v":2,"type":"ping","sentAt":1700000000,"unexpected":true}`)
	if _, err := Decode(input); err == nil {
		t.Fatal("expected unknown field rejection")
	}
}
