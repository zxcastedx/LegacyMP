//go:build cgo

// Package main is the C ABI boundary for the Windows launcher. Build on
// Windows x64 with Go + a cgo-compatible C compiler.
package main

/*
#include <stdlib.h>
*/
import "C"

import (
	"encoding/json"
	"fmt"
	"os"
	"path/filepath"
	"sync"
	"time"
	"unsafe"

	"legacymp.network/internal/core"
	"legacymp.network/internal/protocol"
	"legacymp.network/internal/social"
	"legacymp.network/internal/transport"
)

var runtimeCore = core.New()
var transportMu sync.Mutex
var networkNode *transport.Node
var transportEvents <-chan transport.Event
var socialManager *social.Manager
var socialEvents <-chan social.Event

func refreshTransportStatus(lastError string) {
	transportMu.Lock()
	n := networkNode
	transportMu.Unlock()
	if n == nil {
		runtimeCore.SetTransportStatus(false, "", 0, lastError)
		return
	}
	address := n.ListenAddress()
	peers := n.PeerCount()
	runtimeCore.SetTransportStatus(address != "" || peers > 0, address, peers, lastError)
}

func ensureNode() (*transport.Node, error) {
	transportMu.Lock()
	defer transportMu.Unlock()
	if networkNode != nil {
		return networkNode, nil
	}
	id := runtimeCore.Identity()
	if id == nil {
		var err error
		id, err = runtimeCore.Initialize()
		if err != nil {
			return nil, err
		}
	}
	n, err := transport.NewNode(id)
	if err != nil {
		return nil, err
	}
	configDir, err := os.UserConfigDir()
	if err != nil {
		_ = n.Close()
		return nil, fmt.Errorf("resolve user config directory: %w", err)
	}
	socialPath := filepath.Join(configDir, "LegacyMP", "Network", "social.json")
	sm, err := social.NewPersistent(id, n, socialPath)
	if err != nil {
		_ = n.Close()
		return nil, err
	}
	networkNode = n
	transportEvents = n.Events()
	socialManager = sm
	socialEvents = sm.Events()
	return n, nil
}

func ensureSocialManager() (*social.Manager, error) {
	if runtimeCore.Status().State != core.StateReady {
		return nil, fmt.Errorf("network core is not started")
	}
	if _, err := ensureNode(); err != nil {
		return nil, err
	}
	transportMu.Lock()
	defer transportMu.Unlock()
	if socialManager == nil {
		return nil, fmt.Errorf("social manager unavailable")
	}
	return socialManager, nil
}


//export LM_GetVersion
func LM_GetVersion() *C.char {
	return C.CString(core.ProductVersion)
}

//export LM_Initialize
func LM_Initialize() C.int {
	if _, err := runtimeCore.Initialize(); err != nil {
		return -1
	}
	return 0
}

//export LM_Start
func LM_Start() C.int {
	if err := runtimeCore.Start(); err != nil {
		return -1
	}
	return 0
}

//export LM_Listen
func LM_Listen(address *C.char) C.int {
	if runtimeCore.Status().State != core.StateReady {
		return -2
	}
	n, err := ensureNode()
	if err != nil {
		runtimeCore.SetTransportStatus(false, "", 0, err.Error())
		return -1
	}
	addr := "0.0.0.0:0"
	if address != nil && C.GoString(address) != "" {
		addr = C.GoString(address)
	}
	if _, err := n.Listen(addr); err != nil {
		refreshTransportStatus(err.Error())
		return -1
	}
	refreshTransportStatus("")
	return 0
}

//export LM_Connect
func LM_Connect(address *C.char, expectedUserID *C.char) C.int {
	if runtimeCore.Status().State != core.StateReady {
		return -2
	}
	n, err := ensureNode()
	if err != nil {
		runtimeCore.SetTransportStatus(false, "", 0, err.Error())
		return -1
	}
	addr := ""
	expected := ""
	if address != nil {
		addr = C.GoString(address)
	}
	if expectedUserID != nil {
		expected = C.GoString(expectedUserID)
	}
	if addr == "" {
		return -3
	}
	if err := n.Dial(addr, expected); err != nil {
		refreshTransportStatus(err.Error())
		return -1
	}
	refreshTransportStatus("")
	return 0
}

//export LM_SendMessage
func LM_SendMessage(peerID *C.char, messageType *C.char, payloadJSON *C.char) C.int {
	transportMu.Lock()
	n := networkNode
	transportMu.Unlock()
	if n == nil || peerID == nil || messageType == nil {
		return -1
	}
	payload := json.RawMessage(nil)
	if payloadJSON != nil && C.GoString(payloadJSON) != "" {
		payload = json.RawMessage(C.GoString(payloadJSON))
		if !json.Valid(payload) {
			return -2
		}
	}
	msg := protocol.Envelope{Version: protocol.Version, Type: C.GoString(messageType), SentAt: time.Now().Unix(), Payload: payload}
	if err := n.Send(C.GoString(peerID), msg); err != nil {
		return -1
	}
	return 0
}

//export LM_DiscoverPublicUDP
func LM_DiscoverPublicUDP(stunServer *C.char) *C.char {
	if stunServer == nil {
		return nil
	}
	n, err := ensureNode()
	if err != nil {
		return nil
	}
	address, err := n.DiscoverPublicUDP(C.GoString(stunServer))
	if err != nil {
		runtimeCore.SetTransportStatus(false, "", n.PeerCount(), err.Error())
		return nil
	}
	return C.CString(address)
}

//export LM_GetUDPAddress
func LM_GetUDPAddress() *C.char {
	transportMu.Lock()
	n := networkNode
	transportMu.Unlock()
	if n == nil {
		return nil
	}
	return C.CString(n.UDPAddress())
}

//export LM_SendGameDatagram
func LM_SendGameDatagram(peerID *C.char, data *C.uchar, length C.int) C.int {
	if peerID == nil || data == nil || length <= 0 || length > 1100 {
		return -1
	}
	transportMu.Lock()
	n := networkNode
	transportMu.Unlock()
	if n == nil {
		return -2
	}
	payload := C.GoBytes(unsafe.Pointer(data), length)
	if err := n.SendGameDatagram(C.GoString(peerID), payload); err != nil {
		return -3
	}
	return 0
}

//export LM_GetPeerCount
func LM_GetPeerCount() C.int {
	transportMu.Lock()
	n := networkNode
	transportMu.Unlock()
	if n == nil {
		return 0
	}
	count := n.PeerCount()
	refreshTransportStatus("")
	return C.int(count)
}

//export LM_GetStatus
func LM_GetStatus() *C.char {
	refreshTransportStatus("")
	data, err := json.Marshal(runtimeCore.Status())
	if err != nil {
		return C.CString(`{"state":"error"}`)
	}
	return C.CString(string(data))
}

//export LM_GetNextEvent
func LM_GetNextEvent() *C.char {
	event, ok := runtimeCore.NextEvent()
	if !ok {
		return nil
	}
	data, err := json.Marshal(event)
	if err != nil {
		return nil
	}
	return C.CString(string(data))
}

//export LM_GetNextTransportEvent
func LM_GetNextTransportEvent() *C.char {
	transportMu.Lock()
	ch := transportEvents
	transportMu.Unlock()
	if ch == nil {
		return nil
	}
	select {
	case event := <-ch:
		if event.Type == "peer.message" && event.Message != nil {
			transportMu.Lock()
			sm := socialManager
			transportMu.Unlock()
			if sm != nil {
				if err := sm.Handle(event.PeerID, *event.Message); err != nil {
					event.Error = err.Error()
				}
			}
		}
		data, err := json.Marshal(event)
		if err != nil {
			return nil
		}
		return C.CString(string(data))
	default:
		return nil
	}
}

//export LM_RequestFriend
func LM_RequestFriend(peerID, displayName, message *C.char) C.int {
	sm, err := ensureSocialManager()
	if err != nil || peerID == nil {
		return -1
	}
	name, msg := "", ""
	if displayName != nil {
		name = C.GoString(displayName)
	}
	if message != nil {
		msg = C.GoString(message)
	}
	if err := sm.RequestFriend(C.GoString(peerID), name, msg); err != nil {
		return -1
	}
	return 0
}

//export LM_AcceptFriend
func LM_AcceptFriend(peerID *C.char) C.int {
	sm, err := ensureSocialManager()
	if err != nil || peerID == nil {
		return -1
	}
	if err := sm.AcceptFriend(C.GoString(peerID)); err != nil {
		return -1
	}
	return 0
}

//export LM_RejectFriend
func LM_RejectFriend(peerID *C.char) C.int {
	sm, err := ensureSocialManager()
	if err != nil || peerID == nil {
		return -1
	}
	if err := sm.RejectFriend(C.GoString(peerID)); err != nil {
		return -1
	}
	return 0
}

//export LM_GetFriendsJson
func LM_GetFriendsJson() *C.char {
	sm, err := ensureSocialManager()
	if err != nil {
		return nil
	}
	b, err := json.Marshal(sm.Friends())
	if err != nil {
		return nil
	}
	return C.CString(string(b))
}

//export LM_GetPendingFriendRequestsJson
func LM_GetPendingFriendRequestsJson() *C.char {
	sm, err := ensureSocialManager()
	if err != nil {
		return nil
	}
	b, err := json.Marshal(sm.PendingRequests())
	if err != nil {
		return nil
	}
	return C.CString(string(b))
}

//export LM_PublishPresence
func LM_PublishPresence(online C.int) C.int {
	sm, err := ensureSocialManager()
	if err != nil {
		return -1
	}
	friends := sm.Friends()
	ids := make([]string, 0, len(friends))
	for _, f := range friends {
		ids = append(ids, f.UserID)
	}
	sm.PublishPresence(online != 0, ids)
	return 0
}

//export LM_CreateLobby
func LM_CreateLobby(gameVersion *C.char, playerLimit C.int, approval C.int) *C.char {
	sm, err := ensureSocialManager()
	if err != nil || gameVersion == nil {
		return nil
	}
	lobby, err := sm.CreateLobby(C.GoString(gameVersion), int(playerLimit), approval != 0)
	if err != nil {
		return nil
	}
	data, err := json.Marshal(lobby)
	if err != nil {
		return nil
	}
	return C.CString(string(data))
}

//export LM_InviteToLobby
func LM_InviteToLobby(peerID *C.char) C.int {
	sm, err := ensureSocialManager()
	if err != nil || peerID == nil {
		return -1
	}
	if err := sm.Invite(C.GoString(peerID)); err != nil {
		return -1
	}
	return 0
}

//export LM_RequestLobbyJoin
func LM_RequestLobbyJoin(hostID, lobbyID *C.char) C.int {
	sm, err := ensureSocialManager()
	if err != nil || hostID == nil || lobbyID == nil {
		return -1
	}
	if err := sm.RequestJoin(C.GoString(hostID), C.GoString(lobbyID)); err != nil {
		return -1
	}
	return 0
}

//export LM_ApproveLobbyJoin
func LM_ApproveLobbyJoin(peerID *C.char) C.int {
	sm, err := ensureSocialManager()
	if err != nil || peerID == nil {
		return -1
	}
	if err := sm.ApproveJoin(C.GoString(peerID)); err != nil {
		return -1
	}
	return 0
}

//export LM_LeaveLobby
func LM_LeaveLobby() {
	transportMu.Lock()
	sm := socialManager
	transportMu.Unlock()
	if sm != nil {
		sm.LeaveLobby()
	}
}

//export LM_GetNextSocialEvent
func LM_GetNextSocialEvent() *C.char {
	transportMu.Lock()
	ch := socialEvents
	transportMu.Unlock()
	if ch == nil {
		return nil
	}
	select {
	case event := <-ch:
		data, err := json.Marshal(event)
		if err != nil {
			return nil
		}
		return C.CString(string(data))
	default:
		return nil
	}
}

//export LM_Stop
func LM_Stop() {
	transportMu.Lock()
	n := networkNode
	networkNode = nil
	transportEvents = nil
	socialManager = nil
	socialEvents = nil
	transportMu.Unlock()
	if n != nil {
		_ = n.Close()
	}
	runtimeCore.Stop()
}

//export LM_FreeString
func LM_FreeString(value *C.char) { C.free(unsafe.Pointer(value)) }

func main() {}
