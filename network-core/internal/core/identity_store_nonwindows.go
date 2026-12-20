//go:build !windows

package core

// Non-Windows builds use an ephemeral identity for development and tests.
// The production Windows launcher uses the DPAPI-backed implementation.
func loadOrCreateIdentity() (*Identity, error) { return NewIdentity() }
