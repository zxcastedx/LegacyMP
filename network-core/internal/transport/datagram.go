package transport

import (
	"crypto/aes"
	"crypto/cipher"
	"crypto/sha256"
	"encoding/binary"
	"errors"
	"fmt"
	"sync"
)

const (
	datagramMagic   = "LMPD"
	datagramHeader  = 12 // magic + uint64 sequence
	maxGameDatagram = 1200
)

type secureDatagram struct {
	aead     cipher.AEAD
	prefix   [4]byte
	mu       sync.Mutex
	sendSeq  uint64
	recvMax  uint64
	recvBits uint64
	haveRecv bool
}

func newSecureDatagram(key []byte) (*secureDatagram, error) {
	if len(key) != 32 {
		return nil, fmt.Errorf("datagram key must be 32 bytes, got %d", len(key))
	}
	block, err := aes.NewCipher(key)
	if err != nil {
		return nil, err
	}
	aead, err := cipher.NewGCM(block)
	if err != nil {
		return nil, err
	}
	sum := sha256.Sum256(append([]byte("LegacyMP UDP nonce prefix v1"), key...))
	d := &secureDatagram{aead: aead}
	copy(d.prefix[:], sum[:4])
	return d, nil
}

func (d *secureDatagram) Seal(payload []byte) ([]byte, error) {
	if len(payload) == 0 || len(payload) > maxGameDatagram-datagramHeader-d.aead.Overhead() {
		return nil, errors.New("game datagram payload outside allowed size")
	}
	d.mu.Lock()
	defer d.mu.Unlock()
	if d.sendSeq == ^uint64(0) {
		return nil, errors.New("game datagram sequence exhausted")
	}
	d.sendSeq++
	out := make([]byte, datagramHeader, datagramHeader+len(payload)+d.aead.Overhead())
	copy(out[:4], datagramMagic)
	binary.BigEndian.PutUint64(out[4:12], d.sendSeq)
	nonce := d.nonce(d.sendSeq)
	out = d.aead.Seal(out, nonce[:], payload, out[:datagramHeader])
	return out, nil
}

func (d *secureDatagram) Open(frame []byte) ([]byte, error) {
	if len(frame) < datagramHeader+d.aead.Overhead() || len(frame) > maxGameDatagram {
		return nil, errors.New("invalid encrypted game datagram size")
	}
	if string(frame[:4]) != datagramMagic {
		return nil, errors.New("invalid game datagram magic")
	}
	seq := binary.BigEndian.Uint64(frame[4:12])
	if seq == 0 {
		return nil, errors.New("invalid game datagram sequence")
	}
	d.mu.Lock()
	defer d.mu.Unlock()
	if d.seen(seq) {
		return nil, errors.New("replayed game datagram")
	}
	nonce := d.nonce(seq)
	plain, err := d.aead.Open(nil, nonce[:], frame[datagramHeader:], frame[:datagramHeader])
	if err != nil {
		return nil, errors.New("game datagram authentication failed")
	}
	d.mark(seq)
	return plain, nil
}

func (d *secureDatagram) nonce(seq uint64) [12]byte {
	var n [12]byte
	copy(n[:4], d.prefix[:])
	binary.BigEndian.PutUint64(n[4:], seq)
	return n
}

func (d *secureDatagram) seen(seq uint64) bool {
	if !d.haveRecv || seq > d.recvMax {
		return false
	}
	delta := d.recvMax - seq
	if delta >= 64 {
		return true
	}
	return d.recvBits&(uint64(1)<<delta) != 0
}

func (d *secureDatagram) mark(seq uint64) {
	if !d.haveRecv {
		d.haveRecv, d.recvMax, d.recvBits = true, seq, 1
		return
	}
	if seq > d.recvMax {
		delta := seq - d.recvMax
		if delta >= 64 {
			d.recvBits = 1
		} else {
			d.recvBits = (d.recvBits << delta) | 1
		}
		d.recvMax = seq
		return
	}
	d.recvBits |= uint64(1) << (d.recvMax - seq)
}
