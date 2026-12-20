package social

import (
	"testing"
	"time"

	"legacymp.network/internal/core"
	"legacymp.network/internal/transport"
)

func awaitSocial(t *testing.T, ch <-chan Event, kind string) Event {
	t.Helper()
	deadline := time.After(5 * time.Second)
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
func pumpNode(n *transport.Node, m *Manager, done <-chan struct{}) {
	for {
		select {
		case <-done:
			return
		case e, ok := <-n.Events():
			if !ok {
				return
			}
			if e.Type == "peer.message" && e.Message != nil {
				_ = m.Handle(e.PeerID, *e.Message)
			}
		}
	}
}
func TestEndToEndFriendPresenceAndLobbyFlow(t *testing.T) {
	aID, _ := core.NewIdentity()
	bID, _ := core.NewIdentity()
	a, _ := transport.NewNode(aID)
	b, _ := transport.NewNode(bID)
	defer a.Close()
	defer b.Close()
	ma, _ := New(aID, a)
	mb, _ := New(bID, b)
	done := make(chan struct{})
	defer close(done)
	go pumpNode(a, ma, done)
	go pumpNode(b, mb, done)
	addr, err := a.Listen("127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	if err = b.Dial(addr, aID.UserID); err != nil {
		t.Fatal(err)
	}
	deadline := time.Now().Add(3 * time.Second)
	for (a.PeerCount() != 1 || b.PeerCount() != 1) && time.Now().Before(deadline) {
		time.Sleep(10 * time.Millisecond)
	}
	if err = ma.RequestFriend(bID.UserID, "Player A", "hello"); err != nil {
		t.Fatal(err)
	}
	awaitSocial(t, mb.Events(), "friend.request.received")
	if err = mb.AcceptFriend(aID.UserID); err != nil {
		t.Fatal(err)
	}
	awaitSocial(t, ma.Events(), "friend.added")
	ma.PublishPresence(true, []string{bID.UserID})
	awaitSocial(t, ma.Events(), "presence.published")
	// Presence is sent by each friend to the other.
	mb.PublishPresence(true, []string{aID.UserID})
	awaitSocial(t, ma.Events(), "presence.updated")
	lobby, err := ma.CreateLobby("0.14.0.5.7782", 4, true)
	if err != nil {
		t.Fatal(err)
	}
	if err = ma.Invite(bID.UserID); err != nil {
		t.Fatal(err)
	}
	awaitSocial(t, mb.Events(), "lobby.invited")
	if err = mb.RequestJoin(aID.UserID, lobby.ID); err != nil {
		t.Fatal(err)
	}
	awaitSocial(t, ma.Events(), "lobby.join.requested")
	if err = ma.ApproveJoin(bID.UserID); err != nil {
		t.Fatal(err)
	}
	awaitSocial(t, mb.Events(), "lobby.joined")
}
