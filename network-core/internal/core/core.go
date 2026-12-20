package core

import (
	"encoding/json"
	"errors"
	"sync"
	"time"
)

type State string

const (
	StateStopped  State = "stopped"
	StateStarting State = "starting"
	StateReady    State = "ready"
	StateStopping State = "stopping"
	StateError    State = "error"
)

type Event struct {
	ID   uint64          `json:"id"`
	Type string          `json:"type"`
	At   time.Time       `json:"at"`
	Data json.RawMessage `json:"data,omitempty"`
}

type Status struct {
	State         State  `json:"state"`
	UserID        string `json:"userId,omitempty"`
	NetworkReady  bool   `json:"networkReady"`
	AdapterReady  bool   `json:"adapterReady"`
	ListenAddress string `json:"listenAddress,omitempty"`
	PeerCount     int    `json:"peerCount"`
	LastError     string `json:"lastError,omitempty"`
}

type Core struct {
	mu            sync.Mutex
	state         State
	identity      *Identity
	events        []Event
	nextEvent     uint64
	lastError     string
	networkReady  bool
	listenAddress string
	peerCount     int
}

func New() *Core { return &Core{state: StateStopped} }

// Initialize loads the stable Windows identity from DPAPI-protected storage.
// Non-Windows development builds intentionally use ephemeral identities.
func (c *Core) Initialize() (*Identity, error) {
	c.mu.Lock()
	defer c.mu.Unlock()
	if c.identity != nil {
		return c.identity, nil
	}
	id, err := loadOrCreateIdentity()
	if err != nil {
		c.lastError = err.Error()
		return nil, err
	}
	c.identity = id
	c.pushLocked("identity.created", map[string]string{"userId": id.UserID})
	return id, nil
}

// Start brings up the launcher-owned core lifecycle. The direct transport
// becomes ready only after a listener or authenticated peer connection exists.
func (c *Core) Start() error {
	c.mu.Lock()
	defer c.mu.Unlock()
	if c.identity == nil {
		return errors.New("initialize identity first")
	}
	if c.state == StateReady {
		return nil
	}
	c.state = StateStarting
	c.pushLocked("core.starting", nil)
	c.state = StateReady
	c.pushLocked("core.ready", map[string]bool{"networkReady": false, "adapterReady": false})
	return nil
}

func (c *Core) Stop() {
	c.mu.Lock()
	defer c.mu.Unlock()
	if c.state == StateStopped {
		return
	}
	c.state = StateStopping
	c.pushLocked("core.stopping", nil)
	c.state = StateStopped
	c.networkReady = false
	c.listenAddress = ""
	c.peerCount = 0
	c.pushLocked("core.stopped", nil)
}

func (c *Core) Identity() *Identity {
	c.mu.Lock()
	defer c.mu.Unlock()
	return c.identity
}

// SetTransportStatus records the real direct-transport state. AdapterReady
// remains false until the Wintun data plane is implemented.
func (c *Core) SetTransportStatus(ready bool, address string, peers int, lastError string) {
	c.mu.Lock()
	defer c.mu.Unlock()
	c.networkReady = ready
	c.listenAddress = address
	c.peerCount = peers
	c.lastError = lastError
}

func (c *Core) Status() Status {
	c.mu.Lock()
	defer c.mu.Unlock()
	s := Status{State: c.state, NetworkReady: c.networkReady, AdapterReady: false, ListenAddress: c.listenAddress, PeerCount: c.peerCount, LastError: c.lastError}
	if c.identity != nil {
		s.UserID = c.identity.UserID
	}
	return s
}

func (c *Core) NextEvent() (Event, bool) {
	c.mu.Lock()
	defer c.mu.Unlock()
	if len(c.events) == 0 {
		return Event{}, false
	}
	e := c.events[0]
	c.events = c.events[1:]
	return e, true
}

func (c *Core) pushLocked(kind string, data any) {
	var raw json.RawMessage
	if data != nil {
		raw, _ = json.Marshal(data)
	}
	c.nextEvent++
	c.events = append(c.events, Event{ID: c.nextEvent, Type: kind, At: time.Now().UTC(), Data: raw})
	if len(c.events) > 256 {
		c.events = c.events[len(c.events)-256:]
	}
}
