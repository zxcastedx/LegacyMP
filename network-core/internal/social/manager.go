package social

import (
	"crypto/rand"
	"encoding/hex"
	"encoding/json"
	"errors"
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"sync"
	"time"

	"legacymp.network/internal/core"
	"legacymp.network/internal/protocol"
)

type Sender interface {
	Send(peerID string, msg protocol.Envelope) error
}
type Friend struct {
	UserID      string `json:"userId"`
	DisplayName string `json:"displayName"`
	AddedAt     int64  `json:"addedAt"`
}
type Presence struct {
	UserID    string `json:"userId"`
	Online    bool   `json:"online"`
	LastSeen  int64  `json:"lastSeen"`
	ExpiresAt int64  `json:"expiresAt"`
}
type Lobby struct {
	ID               string   `json:"id"`
	HostUserID       string   `json:"hostUserId"`
	HostDeviceID     string   `json:"hostDeviceId"`
	GameVersion      string   `json:"gameVersion"`
	PlayerLimit      int      `json:"playerLimit"`
	RequiresApproval bool     `json:"requiresApproval"`
	Players          []string `json:"players"`
	CreatedAt        int64    `json:"createdAt"`
}
type Event struct {
	Type   string `json:"type"`
	PeerID string `json:"peerId,omitempty"`
	Data   any    `json:"data,omitempty"`
	Error  string `json:"error,omitempty"`
}
type diskState struct {
	SchemaVersion int               `json:"schemaVersion"`
	Friends       map[string]Friend `json:"friends"`
	Pending       map[string]Friend `json:"pending"`
}

type Manager struct {
	mu           sync.Mutex
	id           *core.Identity
	tx           Sender
	friends      map[string]Friend
	pending      map[string]Friend
	outgoing     map[string]bool
	presence     map[string]Presence
	lobby        *Lobby
	joined       *Lobby
	pendingJoins map[string]bool
	events       chan Event
	storePath    string
}

func New(id *core.Identity, tx Sender) (*Manager, error) { return NewPersistent(id, tx, "") }

// NewPersistent restores the durable friend book and pending inbound requests.
// A blank path keeps the in-memory behavior used by isolated tests.
func NewPersistent(id *core.Identity, tx Sender, path string) (*Manager, error) {
	if err := core.ValidateIdentity(id); err != nil {
		return nil, err
	}
	if tx == nil {
		return nil, errors.New("transport sender is required")
	}
	m := &Manager{id: id, tx: tx, friends: map[string]Friend{}, pending: map[string]Friend{}, outgoing: map[string]bool{}, presence: map[string]Presence{}, pendingJoins: map[string]bool{}, events: make(chan Event, 128), storePath: path}
	if path != "" {
		if err := m.loadLocked(); err != nil {
			return nil, err
		}
	}
	return m, nil
}

func (m *Manager) loadLocked() error {
	b, err := os.ReadFile(m.storePath)
	if errors.Is(err, os.ErrNotExist) {
		return nil
	}
	if err != nil {
		return fmt.Errorf("read social store: %w", err)
	}
	var state diskState
	if err := json.Unmarshal(b, &state); err != nil {
		return fmt.Errorf("decode social store: %w", err)
	}
	if state.SchemaVersion != 1 {
		return fmt.Errorf("unsupported social store schema %d", state.SchemaVersion)
	}
	for id, f := range state.Friends {
		if !validID(id) || f.UserID != id {
			return errors.New("social store contains invalid friend identity")
		}
	}
	for id, f := range state.Pending {
		if !validID(id) || f.UserID != id {
			return errors.New("social store contains invalid pending identity")
		}
	}
	if state.Friends != nil {
		m.friends = state.Friends
	}
	if state.Pending != nil {
		m.pending = state.Pending
	}
	return nil
}

func (m *Manager) persistLocked() error {
	if m.storePath == "" {
		return nil
	}
	if err := os.MkdirAll(filepath.Dir(m.storePath), 0700); err != nil {
		return fmt.Errorf("create social store directory: %w", err)
	}
	state := diskState{SchemaVersion: 1, Friends: m.friends, Pending: m.pending}
	b, err := json.MarshalIndent(state, "", "  ")
	if err != nil {
		return err
	}
	tmp := m.storePath + ".tmp"
	if err := os.WriteFile(tmp, b, 0600); err != nil {
		return fmt.Errorf("write social store: %w", err)
	}
	if err := os.Rename(tmp, m.storePath); err != nil {
		_ = os.Remove(tmp)
		return fmt.Errorf("commit social store: %w", err)
	}
	return nil
}
func (m *Manager) Events() <-chan Event { return m.events }
func (m *Manager) Friends() []Friend {
	m.mu.Lock()
	defer m.mu.Unlock()
	out := make([]Friend, 0, len(m.friends))
	for _, f := range m.friends {
		out = append(out, f)
	}
	return out
}
func (m *Manager) PendingRequests() []Friend {
	m.mu.Lock()
	defer m.mu.Unlock()
	out := make([]Friend, 0, len(m.pending))
	for _, f := range m.pending {
		out = append(out, f)
	}
	return out
}

func (m *Manager) Presence(userID string) (Presence, bool) {
	m.mu.Lock()
	defer m.mu.Unlock()
	p, ok := m.presence[userID]
	if ok && p.ExpiresAt < time.Now().Unix() {
		delete(m.presence, userID)
		return Presence{}, false
	}
	return p, ok
}
func (m *Manager) send(peer, kind string, payload any) error {
	b, err := json.Marshal(payload)
	if err != nil {
		return err
	}
	return m.tx.Send(peer, protocol.Envelope{Version: protocol.Version, Type: kind, SentAt: time.Now().Unix(), Payload: b})
}
func (m *Manager) RequestFriend(peerID, displayName, message string) error {
	if !validID(peerID) || peerID == m.id.UserID {
		return errors.New("invalid target LegacyMP ID")
	}
	displayName = strings.TrimSpace(displayName)
	if len(displayName) > 48 {
		return errors.New("display name is too long")
	}
	m.mu.Lock()
	if _, ok := m.friends[peerID]; ok {
		m.mu.Unlock()
		return errors.New("already friends")
	}
	m.outgoing[peerID] = true
	m.mu.Unlock()
	if err := m.send(peerID, "friend.request", protocol.FriendRequest{FromUserID: m.id.UserID, DisplayName: displayName, Message: truncate(message, 160)}); err != nil {
		m.mu.Lock()
		delete(m.outgoing, peerID)
		m.mu.Unlock()
		return err
	}
	m.emit(Event{Type: "friend.request.sent", PeerID: peerID})
	return nil
}
func (m *Manager) AcceptFriend(peerID string) error {
	m.mu.Lock()
	f, ok := m.pending[peerID]
	m.mu.Unlock()
	if !ok {
		return errors.New("no pending request from peer")
	}
	if err := m.send(peerID, "friend.accept", map[string]string{"fromUserId": m.id.UserID, "displayName": m.id.UserID}); err != nil {
		return err
	}
	m.mu.Lock()
	m.friends[peerID] = Friend{UserID: peerID, DisplayName: f.DisplayName, AddedAt: time.Now().Unix()}
	delete(m.pending, peerID)
	if err := m.persistLocked(); err != nil {
		delete(m.friends, peerID)
		m.pending[peerID] = f
		m.mu.Unlock()
		return err
	}
	m.mu.Unlock()
	m.emit(Event{Type: "friend.added", PeerID: peerID})
	return nil
}
func (m *Manager) RejectFriend(peerID string) error {
	m.mu.Lock()
	if _, ok := m.pending[peerID]; !ok {
		m.mu.Unlock()
		return errors.New("no pending request from peer")
	}
	f := m.pending[peerID]
	delete(m.pending, peerID)
	if err := m.persistLocked(); err != nil {
		m.pending[peerID] = f
		m.mu.Unlock()
		return err
	}
	m.mu.Unlock()
	_ = m.send(peerID, "friend.reject", map[string]string{"fromUserId": m.id.UserID})
	m.emit(Event{Type: "friend.request.rejected", PeerID: peerID})
	return nil
}
func (m *Manager) PublishPresence(online bool, peerIDs []string) {
	now := time.Now().Unix()
	p := protocol.Presence{UserID: m.id.UserID, Online: online, Since: now, ExpiresAt: now + 45}
	for _, id := range peerIDs {
		m.mu.Lock()
		_, friend := m.friends[id]
		m.mu.Unlock()
		if friend {
			_ = m.send(id, "presence.announce", p)
		}
	}
	m.emit(Event{Type: "presence.published", Data: map[string]any{"online": online, "expiresAt": p.ExpiresAt}})
}
func (m *Manager) CreateLobby(gameVersion string, limit int, approval bool) (Lobby, error) {
	if strings.TrimSpace(gameVersion) == "" || len(gameVersion) > 48 {
		return Lobby{}, errors.New("invalid game version")
	}
	if limit < 2 || limit > 32 {
		return Lobby{}, errors.New("player limit must be 2..32")
	}
	id, err := randomID()
	if err != nil {
		return Lobby{}, err
	}
	l := Lobby{ID: id, HostUserID: m.id.UserID, HostDeviceID: m.id.UserID, GameVersion: gameVersion, PlayerLimit: limit, RequiresApproval: approval, Players: []string{m.id.UserID}, CreatedAt: time.Now().Unix()}
	m.mu.Lock()
	if m.lobby != nil {
		m.mu.Unlock()
		return Lobby{}, errors.New("already hosting a lobby")
	}
	m.lobby = &l
	m.mu.Unlock()
	m.emit(Event{Type: "lobby.created", Data: l})
	return l, nil
}
func (m *Manager) Invite(peerID string) error {
	m.mu.Lock()
	l := m.lobby
	_, friend := m.friends[peerID]
	m.mu.Unlock()
	if l == nil {
		return errors.New("not hosting a lobby")
	}
	if !friend {
		return errors.New("only friends can be invited")
	}
	return m.send(peerID, "lobby.invite", protocol.LobbyAdvertisement{LobbyID: l.ID, HostUserID: l.HostUserID, HostDeviceID: l.HostDeviceID, GameVersion: l.GameVersion, ProtocolVersion: protocol.Version, PlayerCount: len(l.Players), PlayerLimit: l.PlayerLimit, RequiresApproval: l.RequiresApproval})
}
func (m *Manager) RequestJoin(hostID, lobbyID string) error {
	if !validID(hostID) || hostID == m.id.UserID {
		return errors.New("invalid lobby host")
	}
	return m.send(hostID, "lobby.join.request", map[string]string{"lobbyId": lobbyID, "userId": m.id.UserID})
}
func (m *Manager) ApproveJoin(peerID string) error {
	m.mu.Lock()
	l := m.lobby
	if l == nil || !m.pendingJoins[peerID] || contains(l.Players, peerID) || len(l.Players) >= l.PlayerLimit {
		m.mu.Unlock()
		return errors.New("no pending join request or lobby unavailable/full")
	}
	delete(m.pendingJoins, peerID)
	l.Players = append(l.Players, peerID)
	copy := *l
	m.mu.Unlock()
	if err := m.send(peerID, "lobby.join.accept", copy); err != nil {
		m.mu.Lock()
		if m.lobby != nil && m.lobby.ID == copy.ID {
			m.lobby.Players = remove(m.lobby.Players, peerID)
		}
		m.mu.Unlock()
		return err
	}
	m.emit(Event{Type: "lobby.player.joined", PeerID: peerID, Data: copy})
	return nil
}

func (m *Manager) LeaveLobby() {
	m.mu.Lock()
	hosted := m.lobby
	joined := m.joined
	m.lobby = nil
	m.joined = nil
	m.pendingJoins = map[string]bool{}
	m.mu.Unlock()
	if hosted != nil {
		for _, p := range hosted.Players {
			if p != m.id.UserID {
				_ = m.send(p, "lobby.leave", map[string]string{"lobbyId": hosted.ID, "userId": m.id.UserID})
			}
		}
	}
	if joined != nil {
		_ = m.send(joined.HostUserID, "lobby.leave", map[string]string{"lobbyId": joined.ID, "userId": m.id.UserID})
	}
	m.emit(Event{Type: "lobby.left"})
}
func (m *Manager) Handle(peerID string, msg protocol.Envelope) error {
	if !validID(peerID) || msg.Version != protocol.Version {
		return errors.New("invalid authenticated peer or protocol version")
	}
	decode := func(v any) error {
		if len(msg.Payload) == 0 {
			return errors.New("missing message payload")
		}
		return json.Unmarshal(msg.Payload, v)
	}
	switch msg.Type {
	case "friend.request":
		var p protocol.FriendRequest
		if err := decode(&p); err != nil {
			return err
		}
		if p.FromUserID != peerID || strings.TrimSpace(p.DisplayName) == "" || len(p.DisplayName) > 48 {
			return errors.New("friend request identity or display name invalid")
		}
		m.mu.Lock()
		previous, existed := m.pending[peerID]
		m.pending[peerID] = Friend{UserID: peerID, DisplayName: p.DisplayName}
		if err := m.persistLocked(); err != nil {
			if existed {
				m.pending[peerID] = previous
			} else {
				delete(m.pending, peerID)
			}
			m.mu.Unlock()
			return err
		}
		m.mu.Unlock()
		m.emit(Event{Type: "friend.request.received", PeerID: peerID, Data: p})
		return nil
	case "friend.accept":
		var p struct {
			FromUserID  string `json:"fromUserId"`
			DisplayName string `json:"displayName"`
		}
		if err := decode(&p); err != nil {
			return err
		}
		if p.FromUserID != peerID {
			return errors.New("friend accept identity mismatch")
		}
		m.mu.Lock()
		if !m.outgoing[peerID] {
			m.mu.Unlock()
			return errors.New("unsolicited friend acceptance")
		}
		delete(m.outgoing, peerID)
		added := Friend{UserID: peerID, DisplayName: truncate(p.DisplayName, 48), AddedAt: time.Now().Unix()}
		m.friends[peerID] = added
		if err := m.persistLocked(); err != nil {
			delete(m.friends, peerID)
			m.outgoing[peerID] = true
			m.mu.Unlock()
			return err
		}
		m.mu.Unlock()
		m.emit(Event{Type: "friend.added", PeerID: peerID})
		return nil
	case "friend.reject":
		m.mu.Lock()
		delete(m.outgoing, peerID)
		m.mu.Unlock()
		m.emit(Event{Type: "friend.request.denied", PeerID: peerID})
		return nil
	case "presence.announce":
		var p protocol.Presence
		if err := decode(&p); err != nil {
			return err
		}
		if p.UserID != peerID || p.ExpiresAt <= time.Now().Unix() || p.ExpiresAt > time.Now().Add(2*time.Minute).Unix() {
			return errors.New("presence lease invalid")
		}
		m.mu.Lock()
		_, isFriend := m.friends[peerID]
		if isFriend {
			m.presence[peerID] = Presence{UserID: peerID, Online: p.Online, LastSeen: time.Now().Unix(), ExpiresAt: p.ExpiresAt}
		}
		m.mu.Unlock()
		if !isFriend {
			return errors.New("presence sender is not a friend")
		}
		m.emit(Event{Type: "presence.updated", PeerID: peerID, Data: p})
		return nil
	case "lobby.invite":
		var p protocol.LobbyAdvertisement
		if err := decode(&p); err != nil {
			return err
		}
		if p.HostUserID != peerID || protocol.ValidateLobby(p) != nil {
			return errors.New("invalid lobby advertisement")
		}
		m.mu.Lock()
		_, isFriend := m.friends[peerID]
		m.mu.Unlock()
		if !isFriend {
			return errors.New("lobby host is not a friend")
		}
		m.emit(Event{Type: "lobby.invited", PeerID: peerID, Data: p})
		return nil
	case "lobby.join.request":
		var p struct {
			LobbyID string `json:"lobbyId"`
			UserID  string `json:"userId"`
		}
		if err := decode(&p); err != nil {
			return err
		}
		if p.UserID != peerID {
			return errors.New("join request identity mismatch")
		}
		m.mu.Lock()
		l := m.lobby
		_, isFriend := m.friends[peerID]
		ok := isFriend && l != nil && l.ID == p.LobbyID && !contains(l.Players, peerID) && len(l.Players) < l.PlayerLimit
		if ok {
			m.pendingJoins[peerID] = true
		}
		m.mu.Unlock()
		if !ok {
			return errors.New("lobby not found, peer is not a friend, or lobby is full")
		}
		m.emit(Event{Type: "lobby.join.requested", PeerID: peerID, Data: p})
		return nil
	case "lobby.join.accept":
		var l Lobby
		if err := decode(&l); err != nil {
			return err
		}
		if l.HostUserID != peerID || l.ID == "" || l.PlayerLimit < 2 || l.PlayerLimit > 32 || !contains(l.Players, m.id.UserID) {
			return errors.New("invalid lobby acceptance")
		}
		m.mu.Lock()
		m.joined = &l
		m.mu.Unlock()
		m.emit(Event{Type: "lobby.joined", PeerID: peerID, Data: l})
		return nil
	case "lobby.leave":
		var p struct {
			LobbyID string `json:"lobbyId"`
			UserID  string `json:"userId"`
		}
		if err := decode(&p); err != nil {
			return err
		}
		if p.UserID != peerID {
			return errors.New("lobby leave identity mismatch")
		}
		m.mu.Lock()
		if m.lobby != nil && m.lobby.ID == p.LobbyID {
			m.lobby.Players = remove(m.lobby.Players, peerID)
		}
		if m.joined != nil && m.joined.ID == p.LobbyID {
			m.joined = nil
		}
		m.mu.Unlock()
		m.emit(Event{Type: "lobby.player.left", PeerID: peerID, Data: p})
		return nil
	default:
		return fmt.Errorf("message %q is not handled by social control", msg.Type)
	}
}
func (m *Manager) emit(e Event) {
	select {
	case m.events <- e:
	default:
	}
}
func validID(s string) bool { return strings.HasPrefix(s, "LMP-") && len(s) >= 12 && len(s) <= 40 }
func randomID() (string, error) {
	b := make([]byte, 16)
	if _, e := rand.Read(b); e != nil {
		return "", e
	}
	return hex.EncodeToString(b), nil
}
func truncate(s string, n int) string {
	if len(s) > n {
		return s[:n]
	}
	return s
}
func contains(a []string, s string) bool {
	for _, v := range a {
		if v == s {
			return true
		}
	}
	return false
}
func remove(a []string, s string) []string {
	out := a[:0]
	for _, v := range a {
		if v != s {
			out = append(out, v)
		}
	}
	return out
}
