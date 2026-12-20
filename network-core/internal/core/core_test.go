package core

import "testing"

func TestIdentityIsStableAndValid(t *testing.T) {
	id, err := NewIdentity()
	if err != nil {
		t.Fatal(err)
	}
	if err := ValidateIdentity(id); err != nil {
		t.Fatal(err)
	}
	if len(id.UserID) < 10 || id.UserID[:4] != "LMP-" {
		t.Fatalf("unexpected ID: %q", id.UserID)
	}
}

func TestLifecycleAndEvents(t *testing.T) {
	c := New()
	if err := c.Start(); err == nil {
		t.Fatal("start must require identity")
	}
	if _, err := c.Initialize(); err != nil {
		t.Fatal(err)
	}
	if err := c.Start(); err != nil {
		t.Fatal(err)
	}
	if got := c.Status().State; got != StateReady {
		t.Fatalf("state=%s", got)
	}
	if c.Status().NetworkReady || c.Status().AdapterReady {
		t.Fatal("core must not claim an unimplemented adapter")
	}
	c.Stop()
	if got := c.Status().State; got != StateStopped {
		t.Fatalf("state=%s", got)
	}
	count := 0
	for {
		if _, ok := c.NextEvent(); !ok {
			break
		}
		count++
	}
	if count < 5 {
		t.Fatalf("expected lifecycle events, got %d", count)
	}
}

func TestTransportStatusIsNotAdapterReady(t *testing.T) {
	c := New()
	c.SetTransportStatus(true, "127.0.0.1:1234", 2, "")
	s := c.Status()
	if !s.NetworkReady || s.AdapterReady || s.PeerCount != 2 || s.ListenAddress != "127.0.0.1:1234" {
		t.Fatalf("unexpected transport status: %#v", s)
	}
}

func TestOutboundPeerMakesNetworkReady(t *testing.T) {
	c := New()
	c.SetTransportStatus(true, "", 1, "")
	if !c.Status().NetworkReady {
		t.Fatal("connected outbound peer must make transport ready")
	}
}
