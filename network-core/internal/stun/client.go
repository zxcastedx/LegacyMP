// Package stun implements the minimal RFC 5389 Binding request needed to
// discover the public UDP mapping of a LegacyMP node. It does not provide
// rendezvous or guarantee NAT traversal.
package stun

import (
	"crypto/rand"
	"encoding/binary"
	"errors"
	"fmt"
	"io"
	"net"
	"time"
)

const (
	bindingRequest          = 0x0001
	bindingSuccess          = 0x0101
	magicCookie      uint32 = 0x2112A442
	mappedAddress           = 0x0001
	xorMappedAddress        = 0x0020
)

func NewBindingRequest() ([]byte, []byte, error) {
	request := make([]byte, 20)
	binary.BigEndian.PutUint16(request[0:2], bindingRequest)
	binary.BigEndian.PutUint32(request[4:8], magicCookie)
	if _, err := io.ReadFull(rand.Reader, request[8:20]); err != nil {
		return nil, nil, err
	}
	return request, append([]byte(nil), request[8:20]...), nil
}

func ParseBindingResponse(data, transactionID []byte) (*net.UDPAddr, error) {
	return parseBindingResponse(data, transactionID)
}

// Discover is a standalone diagnostic helper. The transport should use its
// own bound UDP socket and NewBindingRequest/ParseBindingResponse so the STUN
// mapping belongs to the exact socket used for game datagrams.
func Discover(server string, timeout time.Duration) (*net.UDPAddr, error) {
	if timeout <= 0 {
		timeout = 3 * time.Second
	}
	remote, err := net.ResolveUDPAddr("udp4", server)
	if err != nil {
		return nil, fmt.Errorf("resolve STUN server: %w", err)
	}
	conn, err := net.DialUDP("udp4", nil, remote)
	if err != nil {
		return nil, fmt.Errorf("dial STUN server: %w", err)
	}
	defer conn.Close()
	_ = conn.SetDeadline(time.Now().Add(timeout))
	request, transactionID, err := NewBindingRequest()
	if err != nil {
		return nil, err
	}
	if _, err := conn.Write(request); err != nil {
		return nil, fmt.Errorf("send STUN request: %w", err)
	}
	response := make([]byte, 1500)
	n, err := conn.Read(response)
	if err != nil {
		return nil, fmt.Errorf("read STUN response: %w", err)
	}
	return parseBindingResponse(response[:n], transactionID)
}

func parseBindingResponse(data, transactionID []byte) (*net.UDPAddr, error) {
	if len(data) < 20 {
		return nil, errors.New("truncated STUN response")
	}
	if binary.BigEndian.Uint16(data[:2]) != bindingSuccess {
		return nil, errors.New("STUN server returned non-success response")
	}
	if binary.BigEndian.Uint32(data[4:8]) != magicCookie {
		return nil, errors.New("invalid STUN magic cookie")
	}
	if len(transactionID) != 12 || string(data[8:20]) != string(transactionID) {
		return nil, errors.New("STUN transaction ID mismatch")
	}
	length := int(binary.BigEndian.Uint16(data[2:4]))
	if length > len(data)-20 {
		return nil, errors.New("truncated STUN attributes")
	}
	for offset, end := 20, 20+length; offset+4 <= end; {
		typ := binary.BigEndian.Uint16(data[offset : offset+2])
		size := int(binary.BigEndian.Uint16(data[offset+2 : offset+4]))
		start := offset + 4
		next := start + ((size + 3) &^ 3)
		if start+size > end || next > end {
			return nil, errors.New("malformed STUN attribute")
		}
		if (typ == xorMappedAddress || typ == mappedAddress) && size >= 8 {
			family := data[start+1]
			port := binary.BigEndian.Uint16(data[start+2 : start+4])
			if typ == xorMappedAddress {
				port ^= uint16(magicCookie >> 16)
			}
			switch family {
			case 0x01:
				if size != 8 {
					return nil, errors.New("invalid IPv4 mapped address")
				}
				ip := append([]byte(nil), data[start+4:start+8]...)
				if typ == xorMappedAddress {
					var cookie [4]byte
					binary.BigEndian.PutUint32(cookie[:], magicCookie)
					for i := range ip {
						ip[i] ^= cookie[i]
					}
				}
				return &net.UDPAddr{IP: net.IP(ip), Port: int(port)}, nil
			case 0x02:
				if size != 20 {
					return nil, errors.New("invalid IPv6 mapped address")
				}
				ip := append([]byte(nil), data[start+4:start+20]...)
				if typ == xorMappedAddress {
					mask := append([]byte(nil), data[4:20]...)
					for i := range ip {
						ip[i] ^= mask[i]
					}
				}
				return &net.UDPAddr{IP: net.IP(ip), Port: int(port)}, nil
			}
		}
		offset = next
	}
	return nil, errors.New("STUN response has no mapped address")
}
