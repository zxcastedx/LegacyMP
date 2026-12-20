//go:build windows

package core

import (
	"crypto/ed25519"
	"encoding/json"
	"fmt"
	"os"
	"path/filepath"
	"runtime"
	"syscall"
	"unsafe"
)

const cryptProtectUIForbidden = 0x1

type dataBlob struct {
	Size uint32
	Data *byte
}

var (
	crypt32       = syscall.NewLazyDLL("crypt32.dll")
	kernel32      = syscall.NewLazyDLL("kernel32.dll")
	procProtect   = crypt32.NewProc("CryptProtectData")
	procUnprotect = crypt32.NewProc("CryptUnprotectData")
	procLocalFree = kernel32.NewProc("LocalFree")
)

type identityFile struct {
	PublicKey  []byte `json:"publicKey"`
	PrivateKey []byte `json:"privateKey"`
	UserID     string `json:"userId"`
}

func loadOrCreateIdentity() (*Identity, error) {
	path, err := identityPath()
	if err != nil {
		return nil, err
	}
	ciphertext, err := os.ReadFile(path)
	if err == nil {
		plain, err := dpapiUnprotect(ciphertext)
		if err != nil {
			return nil, fmt.Errorf("decrypt LegacyMP identity: %w", err)
		}
		var saved identityFile
		if err := json.Unmarshal(plain, &saved); err != nil {
			return nil, fmt.Errorf("decode LegacyMP identity: %w", err)
		}
		id := &Identity{PublicKey: ed25519.PublicKey(saved.PublicKey), PrivateKey: ed25519.PrivateKey(saved.PrivateKey), UserID: saved.UserID}
		if err := ValidateIdentity(id); err != nil {
			return nil, fmt.Errorf("validate saved LegacyMP identity: %w", err)
		}
		return id, nil
	}
	if !os.IsNotExist(err) {
		return nil, fmt.Errorf("read LegacyMP identity: %w", err)
	}

	id, err := NewIdentity()
	if err != nil {
		return nil, err
	}
	plain, err := json.Marshal(identityFile{PublicKey: []byte(id.PublicKey), PrivateKey: []byte(id.PrivateKey), UserID: id.UserID})
	if err != nil {
		return nil, err
	}
	ciphertext, err = dpapiProtect(plain)
	if err != nil {
		return nil, fmt.Errorf("protect LegacyMP identity: %w", err)
	}
	if err := os.MkdirAll(filepath.Dir(path), 0700); err != nil {
		return nil, err
	}
	tmp := path + ".tmp"
	if err := os.WriteFile(tmp, ciphertext, 0600); err != nil {
		return nil, err
	}
	if err := os.Rename(tmp, path); err != nil {
		_ = os.Remove(tmp)
		return nil, err
	}
	return id, nil
}

func identityPath() (string, error) {
	base, err := os.UserConfigDir()
	if err != nil {
		return "", err
	}
	return filepath.Join(base, "LegacyMP", "identity.dat"), nil
}

func dpapiProtect(input []byte) ([]byte, error) {
	if len(input) == 0 {
		return nil, fmt.Errorf("cannot protect empty identity")
	}
	in := dataBlob{Size: uint32(len(input)), Data: &input[0]}
	var out dataBlob
	r1, _, callErr := procProtect.Call(uintptr(unsafe.Pointer(&in)), 0, 0, 0, 0, cryptProtectUIForbidden, uintptr(unsafe.Pointer(&out)))
	runtime.KeepAlive(input)
	if r1 == 0 {
		return nil, fmt.Errorf("CryptProtectData failed: %v", callErr)
	}
	defer procLocalFree.Call(uintptr(unsafe.Pointer(out.Data)))
	return append([]byte(nil), unsafe.Slice(out.Data, out.Size)...), nil
}

func dpapiUnprotect(input []byte) ([]byte, error) {
	if len(input) == 0 {
		return nil, fmt.Errorf("encrypted identity is empty")
	}
	in := dataBlob{Size: uint32(len(input)), Data: &input[0]}
	var out dataBlob
	r1, _, callErr := procUnprotect.Call(uintptr(unsafe.Pointer(&in)), 0, 0, 0, 0, cryptProtectUIForbidden, uintptr(unsafe.Pointer(&out)))
	runtime.KeepAlive(input)
	if r1 == 0 {
		return nil, fmt.Errorf("CryptUnprotectData failed: %v", callErr)
	}
	defer procLocalFree.Call(uintptr(unsafe.Pointer(out.Data)))
	return append([]byte(nil), unsafe.Slice(out.Data, out.Size)...), nil
}
