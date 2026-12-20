package core

import (
	"crypto/ed25519"
	"crypto/rand"
	"crypto/sha256"
	"encoding/base32"
	"errors"
	"strings"
)

type Identity struct {
	PublicKey  ed25519.PublicKey  `json:"publicKey"`
	PrivateKey ed25519.PrivateKey `json:"privateKey"`
	UserID     string             `json:"userId"`
}

// NewIdentity creates a local cryptographic identity. Persistence is handled by the core storage layer so platform-specific
// protected storage can be used without coupling key generation to the OS.
func NewIdentity() (*Identity, error) {
	pub, priv, err := ed25519.GenerateKey(rand.Reader)
	if err != nil {
		return nil, err
	}
	sum := sha256.Sum256(pub)
	id := base32.StdEncoding.WithPadding(base32.NoPadding).EncodeToString(sum[:10])
	return &Identity{PublicKey: pub, PrivateKey: priv, UserID: "LMP-" + strings.ToUpper(id)}, nil
}

func ValidateIdentity(i *Identity) error {
	if i == nil {
		return errors.New("identity is nil")
	}
	if len(i.PublicKey) != ed25519.PublicKeySize || len(i.PrivateKey) != ed25519.PrivateKeySize {
		return errors.New("invalid Ed25519 key size")
	}
	derived, ok := i.PrivateKey.Public().(ed25519.PublicKey)
	if !ok || !derived.Equal(i.PublicKey) {
		return errors.New("public/private key mismatch")
	}
	sum := sha256.Sum256(i.PublicKey)
	id := "LMP-" + strings.ToUpper(base32.StdEncoding.WithPadding(base32.NoPadding).EncodeToString(sum[:10]))
	if i.UserID != id {
		return errors.New("user ID does not match public key")
	}
	return nil
}
