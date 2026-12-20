package protocol

import "encoding/json"

const Version = 2
const StreamProtocol = "/legacymp/control/2.0.0"
const GameDatagramProtocol = "/legacymp/game/2.0.0"

type Envelope struct {
	Version   int             `json:"v"`
	Type      string          `json:"type"`
	RequestID string          `json:"requestId,omitempty"`
	SentAt    int64           `json:"sentAt"`
	Payload   json.RawMessage `json:"payload,omitempty"`
}

type FriendRequest struct {
	FromUserID   string `json:"fromUserId"`
	FromDeviceID string `json:"fromDeviceId"`
	DisplayName  string `json:"displayName"`
	Message      string `json:"message,omitempty"`
}

type Presence struct {
	UserID    string `json:"userId"`
	DeviceID  string `json:"deviceId"`
	Online    bool   `json:"online"`
	Since     int64  `json:"since"`
	ExpiresAt int64  `json:"expiresAt"`
}

type LobbyAdvertisement struct {
	LobbyID          string `json:"lobbyId"`
	HostUserID       string `json:"hostUserId"`
	HostDeviceID     string `json:"hostDeviceId"`
	GameVersion      string `json:"gameVersion"`
	ProtocolVersion  int    `json:"protocolVersion"`
	PlayerCount      int    `json:"playerCount"`
	PlayerLimit      int    `json:"playerLimit"`
	RequiresApproval bool   `json:"requiresApproval"`
}
