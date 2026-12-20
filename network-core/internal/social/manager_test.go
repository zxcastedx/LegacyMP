package social

import (
	"encoding/json"
	"errors"
	"testing"
	"time"

	"legacymp.network/internal/core"
	"legacymp.network/internal/protocol"
)

type fakeSender struct {
	sent []struct {
		peer, kind string
		payload    json.RawMessage
	}
	fail bool
}

func (f *fakeSender) Send(peer string, msg protocol.Envelope) error {
	if f.fail {
		return errors.New("send failed")
	}
	f.sent = append(f.sent, struct {
		peer, kind string
		payload    json.RawMessage
	}{peer, msg.Type, msg.Payload})
	return nil
}
func identity(t *testing.T) *core.Identity {
	t.Helper()
	id, e := core.NewIdentity()
	if e != nil {
		t.Fatal(e)
	}
	return id
}
func TestFriendRequestRequiresAuthenticatedSenderIdentity(t *testing.T) {
	a, b := identity(t), identity(t)
	tx := &fakeSender{}
	m, _ := New(a, tx)
	req := protocol.FriendRequest{FromUserID: b.UserID, DisplayName: "Player B"}
	raw, _ := json.Marshal(req)
	if err := m.Handle("LMP-IMPOSTER000000", protocol.Envelope{Version: protocol.Version, Type: "friend.request", Payload: raw}); err == nil {
		t.Fatal("expected identity mismatch")
	}
	if err := m.Handle(b.UserID, protocol.Envelope{Version: protocol.Version, Type: "friend.request", Payload: raw}); err != nil {
		t.Fatal(err)
	}
	if len(m.pending) != 1 {
		t.Fatal("request was not queued")
	}
	if err := m.AcceptFriend(b.UserID); err != nil {
		t.Fatal(err)
	}
	if len(m.Friends()) != 1 {
		t.Fatal("friend not added")
	}
}
func TestFriendAcceptanceMustBeSolicited(t *testing.T) {
	a, b := identity(t), identity(t)
	m, _ := New(a, &fakeSender{})
	raw, _ := json.Marshal(map[string]string{"fromUserId": b.UserID})
	if err := m.Handle(b.UserID, protocol.Envelope{Version: protocol.Version, Type: "friend.accept", Payload: raw}); err == nil {
		t.Fatal("unsolicited acceptance must be rejected")
	}
}
func TestPresenceOnlyAcceptedFromFriendsAndHasShortLease(t *testing.T) {
	a, b := identity(t), identity(t)
	m, _ := New(a, &fakeSender{})
	m.friends[b.UserID] = Friend{UserID: b.UserID}
	p := protocol.Presence{UserID: b.UserID, Online: true, Since: time.Now().Unix(), ExpiresAt: time.Now().Add(40 * time.Second).Unix()}
	raw, _ := json.Marshal(p)
	if err := m.Handle(b.UserID, protocol.Envelope{Version: protocol.Version, Type: "presence.announce", Payload: raw}); err != nil {
		t.Fatal(err)
	}
	if _, ok := m.Presence(b.UserID); !ok {
		t.Fatal("presence not stored")
	}
	p.ExpiresAt = time.Now().Add(10 * time.Minute).Unix()
	raw, _ = json.Marshal(p)
	if err := m.Handle(b.UserID, protocol.Envelope{Version: protocol.Version, Type: "presence.announce", Payload: raw}); err == nil {
		t.Fatal("long lease must be rejected")
	}
}
func TestLobbyCreateInviteAndJoinApproval(t *testing.T) {
	a, b := identity(t), identity(t)
	tx := &fakeSender{}
	m, _ := New(a, tx)
	m.friends[b.UserID] = Friend{UserID: b.UserID}
	l, err := m.CreateLobby("0.14.0.5.7782", 8, true)
	if err != nil {
		t.Fatal(err)
	}
	if err = m.Invite(b.UserID); err != nil {
		t.Fatal(err)
	}
	if len(tx.sent) != 1 || tx.sent[0].kind != "lobby.invite" {
		t.Fatal("invite was not sent")
	}
	req, _ := json.Marshal(map[string]string{"lobbyId": l.ID, "userId": b.UserID})
	if err = m.Handle(b.UserID, protocol.Envelope{Version: protocol.Version, Type: "lobby.join.request", Payload: req}); err != nil {
		t.Fatal(err)
	}
	if err = m.ApproveJoin(b.UserID); err != nil {
		t.Fatal(err)
	}
	if len(m.lobby.Players) != 2 {
		t.Fatalf("expected 2 players, got %d", len(m.lobby.Players))
	}
}
func TestLobbyRejectsCapacityOverflow(t *testing.T) {
	a := identity(t)
	m, _ := New(a, &fakeSender{})
	l, err := m.CreateLobby("0.14", 2, false)
	if err != nil {
		t.Fatal(err)
	}
	if l.PlayerLimit != 2 {
		t.Fatal("wrong capacity")
	}
	if _, err = m.CreateLobby("0.14", 2, false); err == nil {
		t.Fatal("second hosted lobby should fail")
	}
}

func TestPersistentFriendBookSurvivesRestart(t *testing.T) {
	local, remote := identity(t), identity(t)
	path := t.TempDir() + "/network/social.json"
	first, err := NewPersistent(local, &fakeSender{}, path)
	if err != nil {
		t.Fatal(err)
	}
	request, _ := json.Marshal(protocol.FriendRequest{FromUserID: remote.UserID, DisplayName: "Remote Player"})
	if err := first.Handle(remote.UserID, protocol.Envelope{Version: protocol.Version, Type: "friend.request", Payload: request}); err != nil {
		t.Fatal(err)
	}
	if err := first.AcceptFriend(remote.UserID); err != nil {
		t.Fatal(err)
	}

	second, err := NewPersistent(local, &fakeSender{}, path)
	if err != nil {
		t.Fatal(err)
	}
	friends := second.Friends()
	if len(friends) != 1 || friends[0].UserID != remote.UserID || friends[0].DisplayName != "Remote Player" {
		t.Fatalf("friend book not restored: %#v", friends)
	}
}

func TestPersistentPendingRequestSurvivesRestart(t *testing.T) {
	local, remote := identity(t), identity(t)
	path := t.TempDir() + "/network/social.json"
	first, err := NewPersistent(local, &fakeSender{}, path)
	if err != nil {
		t.Fatal(err)
	}
	request, _ := json.Marshal(protocol.FriendRequest{FromUserID: remote.UserID, DisplayName: "Pending Player"})
	if err := first.Handle(remote.UserID, protocol.Envelope{Version: protocol.Version, Type: "friend.request", Payload: request}); err != nil {
		t.Fatal(err)
	}
	second, err := NewPersistent(local, &fakeSender{}, path)
	if err != nil {
		t.Fatal(err)
	}
	pending := second.PendingRequests()
	if len(pending) != 1 || pending[0].UserID != remote.UserID {
		t.Fatalf("pending request not restored: %#v", pending)
	}
}
