-- LegacyMP network module
-- LegacyMP - Lua network client for BeamNG.drive 0.14.0.5
--
-- Target game: BeamNG.drive 0.14.0.5.7782 (LuaJIT 2.1, LuaSocket 3.0-rc1).
-- Server:      server/server.py, UDP, protocol v1, default port 27015.
--
-- Loaded by the LegacyMP installer.
--
-- Vehicle state is supplied by btGameplay; sendTestState() remains a network probe.

local M = {}

M.version = '0.9.1'
M.protocolVersion = 1

local LOG_TAG = 'legacyMPNetwork'
local PROTOCOL_VERSION = M.protocolVersion

local DEFAULT_HOST = '127.0.0.1'
local DEFAULT_PORT = 27015
local DEFAULT_ROOM = 'TEST'
local DEFAULT_NICK = 'Player'

local PING_INTERVAL_MS = 2000
local HELLO_RETRY_MS = 1000
local HELLO_TIMEOUT_MS = 6000
local MAX_HELLO_ATTEMPTS = 6
local SERVER_TIMEOUT_MS = 10000
local PING_EXPIRE_MS = 15000
local MAX_RX_PER_UPDATE = 64
local MAX_PACKET_BYTES = 8192
local MAX_SEND_BYTES = 4096 -- server limit from server/server.py
local MAX_NICK_BYTES = 24
local MAX_ROOM_LEN = 16

-- LuaSocket is available in BeamNG 0.14.0.5. Both names were observed:
-- require('socket') works in the GE and console environments; the fallback
-- keeps the module loadable on installations where only socket.socket exists.
local socket = nil
do
  local ok, s = pcall(require, 'socket')
  if ok and type(s) == 'table' and type(s.udp) == 'function' then
    socket = s
  else
    local ok2, s2 = pcall(require, 'socket.socket')
    if ok2 and type(s2) == 'table' and type(s2.udp) == 'function' then
      socket = s2
    end
  end
end

-- ---------------------------------------------------------------------------
-- Time and logging
-- ---------------------------------------------------------------------------

local function nowMs()
  if socket and type(socket.gettime) == 'function' then
    return math.floor(socket.gettime() * 1000)
  end
  return math.floor(os.clock() * 1000)
end

-- Session-relative milliseconds are used for client_time. BeamNG's jsonEncode
-- formats numbers with %g, so a full epoch-millisecond value would lose
-- precision (e.g. 1.79528e+12). Small relative values survive JSON encoding.
local timeEpochMs = nowMs()
local function sessionMs()
  local value = nowMs() - timeEpochMs
  if value < 0 then return 0 end
  return value
end

local function logMsg(level, message)
  local text = tostring(message)
  local logFn = rawget(_G, 'log')
  if type(logFn) == 'function' then
    pcall(logFn, level, LOG_TAG, text)
  end
  if level ~= 'D' then
    pcall(print, '[' .. LOG_TAG .. '] ' .. text)
  end
end

local function uiMessage(text, ttl)
  local fn = rawget(_G, 'ui_message')
  if type(fn) == 'function' then
    pcall(fn, tostring(text), ttl or 4, LOG_TAG)
  end
end

-- ---------------------------------------------------------------------------
-- Configuration and runtime state
-- ---------------------------------------------------------------------------

local cfg = {
  host = DEFAULT_HOST,
  port = DEFAULT_PORT,
  room = DEFAULT_ROOM,
  nickname = DEFAULT_NICK,
  playerLimit = 10,
  password = '',
  serverTimeoutMs = SERVER_TIMEOUT_MS,
}

local stats = {
  packetsSent = 0,
  packetsReceived = 0,
  bytesSent = 0,
  bytesReceived = 0,
  pingsSent = 0,
  pongsReceived = 0,
  pingsLost = 0,
  statesSent = 0,
  statesReceived = 0,
  peerJoined = 0,
  peerLeft = 0,
  invalidPackets = 0,
  sendErrors = 0,
  receiveErrors = 0,
  serverErrors = 0,
  internalErrors = 0,
}

local rt = {
  state = 'disconnected', -- disconnected | connecting | connected | error
  sock = nil,
  playerId = nil,
  role = nil,
  maxPlayers = nil,
  peers = {},            -- [player_id] = nickname
  peerRoles = {},
  peerOrder = {},        -- ordered player_id list for status()
  lastPeerState = nil,
  pendingPeerStates = {},
  trafficSeen = {},
  lastQuick = nil,
  sharedMarker = nil,
  pendingTimeOfDay = nil,
  pendingGroupTeleport = nil,
  checkpoint = nil,
  spawnPoint = nil,
  lastError = nil,
  recentErrors = {},
  lastDisconnectReason = nil,
  lastPacketType = nil,
  lastRxAt = 0,
  lastTxAt = 0,
  lastPongAt = 0,
  lastReceiveError = nil,
  lastReceiveErrorAt = 0,
  connectStartedAt = 0,
  connectedAt = 0,
  nextHelloAt = 0,
  helloAttempts = 0,
  nextPingAt = 0,
  pingSeq = 0,
  stateSeq = 0,
  pendingPings = {},     -- [ping_seq] = sent_at_ms
  rttMs = nil,
  rttAvgMs = nil,
  jitterMs = nil,
}

local function rememberError(message)
  local errors=rt.recentErrors
  errors[#errors+1]=tostring(message)
  if #errors>5 then table.remove(errors,1) end
end

-- ---------------------------------------------------------------------------
-- Small helpers
-- ---------------------------------------------------------------------------

local function trim(value)
  local s = tostring(value)
  s = s:gsub('^%s+', '')
  s = s:gsub('%s+$', '')
  return s
end

local function resetStats()
  for key in pairs(stats) do
    stats[key] = 0
  end
end

local function clearSessionEvents()
  rt.lastQuick = nil
  rt.sharedMarker = nil
  rt.pendingTimeOfDay = nil
  rt.pendingGroupTeleport = nil
  rt.checkpoint = nil
  rt.spawnPoint = nil
end

local function peerCount()
  local count = 0
  for _ in pairs(rt.peers) do count = count + 1 end
  return count
end

local function addPeer(playerId, nickname, role)
  if type(playerId) ~= 'string' or playerId == '' then return false end
  if rt.peers[playerId] == nil then
    rt.peerOrder[#rt.peerOrder + 1] = playerId
  end
  rt.peers[playerId] = tostring(nickname or '?')
  rt.peerRoles[playerId] = type(role)=='string' and role or 'PLAYER'
  return true
end

local function removePeer(playerId)
  if type(playerId) ~= 'string' then return false end
  local existed = rt.peers[playerId] ~= nil
  rt.peers[playerId] = nil
  rt.peerRoles[playerId] = nil
  for i = #rt.peerOrder, 1, -1 do
    if rt.peerOrder[i] == playerId then
      table.remove(rt.peerOrder, i)
    end
  end
  if rt.lastPeerState and rt.lastPeerState.player_id == playerId then
    rt.lastPeerState = nil
  end
  rt.pendingPeerStates[playerId] = nil
  return existed
end

local function fmtVec(value)
  if type(value) ~= 'table' then return 'nil' end
  local parts = {}
  local count = #value
  if count > 4 then count = 4 end
  for i = 1, count do
    parts[i] = tostring(value[i])
  end
  return '[' .. table.concat(parts, ',') .. ']'
end

local function fmtPeerState(value)
  if type(value) ~= 'table' then return 'none' end
  local state = type(value.state) == 'table' and value.state or {}
  return string.format('from=%s seq=%s pos=%s rot=%s vel=%s',
    tostring(value.nickname or value.player_id or '?'),
    tostring(value.seq),
    fmtVec(state.position),
    fmtVec(state.rotation),
    fmtVec(state.velocity))
end

local function getRealVehicleData()
  local vid = be:getPlayerVehicleID(0)
  if vid == -1 then
    logMsg('D', 'No vehicle found for player 0')
    return nil
  end
  local obj = scenetree.findObjectById(vid)
  if not obj then return nil end

  local pos = obj:getPosition()
  local rot = obj:getRotation()
  local vel = obj:getVelocity()

  return {
    position = {pos.x, pos.y, pos.z},
    rotation = {rot.x, rot.y, rot.z, rot.w},
    velocity = {vel.x, vel.y, vel.z}
  }
end

-- ---------------------------------------------------------------------------
-- Socket lifecycle
-- ---------------------------------------------------------------------------

local function closeSocket()
  if rt.sock then
    local sock = rt.sock
    rt.sock = nil
    pcall(function() sock:close() end)
  end
end

local function failConnection(message, sendLeave)
  if sendLeave and rt.sock then
    local ok, payload = pcall(jsonEncode, { type = 'LEAVE' })
    if ok and type(payload) == 'string' then
      pcall(function() rt.sock:send(payload) end)
    end
  end
  closeSocket()
  rt.state = 'error'
  rt.lastError = tostring(message)
  rememberError(rt.lastError)
  rt.playerId = nil
  rt.role = nil
  rt.maxPlayers = nil
  rt.peers = {}
  rt.peerRoles = {}
  rt.peerOrder = {}
  rt.lastPeerState = nil
  rt.pendingPeerStates = {}
  rt.trafficSeen = {}
  clearSessionEvents()
  rt.pendingPings = {}
  rt.nextPingAt = 0
  rt.nextHelloAt = 0
  rt.lastDisconnectReason = 'error'
  logMsg('E', rt.lastError)
  uiMessage('Error: ' .. rt.lastError, 7)
end

-- ---------------------------------------------------------------------------
-- Packet sending
-- ---------------------------------------------------------------------------

local function sendPacket(packet)
  if not rt.sock then
    return false, 'socket is not open'
  end
  local okEncode, payload = pcall(jsonEncode, packet)
  if not okEncode or type(payload) ~= 'string' then
    stats.sendErrors = stats.sendErrors + 1
    rt.lastError = 'jsonEncode failed: ' .. tostring(payload)
    rememberError(rt.lastError)
    return false, rt.lastError
  end
  if #payload > MAX_SEND_BYTES then
    stats.sendErrors = stats.sendErrors + 1
    rt.lastError = string.format('packet too large: %d bytes (server limit %d)',
      #payload, MAX_SEND_BYTES)
    rememberError(rt.lastError)
    return false, rt.lastError
  end
  local okSend, sent, sendErr = pcall(rt.sock.send, rt.sock, payload)
  if not okSend then
    stats.sendErrors = stats.sendErrors + 1
    rt.lastError = 'send failed: ' .. tostring(sent)
    rememberError(rt.lastError)
    return false, rt.lastError
  end
  if not sent then
    stats.sendErrors = stats.sendErrors + 1
    rt.lastError = 'send failed: ' .. tostring(sendErr)
    rememberError(rt.lastError)
    return false, rt.lastError
  end
  stats.packetsSent = stats.packetsSent + 1
  stats.bytesSent = stats.bytesSent + sent
  rt.lastTxAt = nowMs()
  return true
end

local function sendHello()
  rt.helloAttempts = rt.helloAttempts + 1
  local ok, err = sendPacket({
    type = 'HELLO',
    version = PROTOCOL_VERSION,
    room = cfg.room,
    nickname = cfg.nickname,
    player_limit = cfg.playerLimit,
    password = cfg.password or '',
    create = not (os and os.getenv and os.getenv('LMP_CREATE')=='0'),
  })
  if not ok then
    failConnection('HELLO send failed: ' .. tostring(err), false)
    return false
  end
  rt.nextHelloAt = nowMs() + HELLO_RETRY_MS
  logMsg('D', string.format('HELLO sent (attempt %d)', rt.helloAttempts))
  return true
end

local function sendPing()
  rt.pingSeq = rt.pingSeq + 1
  local seq = rt.pingSeq
  local sentAt = nowMs()
  local ok, err = sendPacket({
    type = 'PING',
    seq = seq,
    client_time = sessionMs(),
  })
  if not ok then
    failConnection('PING send failed: ' .. tostring(err), false)
    return false
  end
  rt.pendingPings[seq] = sentAt
  stats.pingsSent = stats.pingsSent + 1
  rt.nextPingAt = sentAt + PING_INTERVAL_MS
  return true
end

-- Включать ли авто-отправку состояния
-- Gameplay owns the snapshot cadence and schema. Keep transport passive.
M.autoUpdate = false
local AUTO_UPDATE_INTERVAL = 0.05 -- 20 раз в секунду
local nextAutoUpdateAt = 0

-- ---------------------------------------------------------------------------
-- Incoming packet handlers
-- ---------------------------------------------------------------------------

local function handleWelcome(packet)
  if rt.state == 'connected' then
    logMsg('W', 'duplicate WELCOME ignored')
    return
  end
  if rt.state ~= 'connecting' then
    logMsg('W', 'unexpected WELCOME in state ' .. tostring(rt.state))
    return
  end
  if tonumber(packet.version) ~= PROTOCOL_VERSION then
    failConnection(string.format('protocol mismatch: server=%s client=%d',
      tostring(packet.version), PROTOCOL_VERSION), false)
    return
  end
  if type(packet.player_id) ~= 'string' or packet.player_id == '' then
    failConnection('WELCOME without player_id', false)
    return
  end

  rt.state = 'connected'
  rt.playerId = packet.player_id
  rt.role = type(packet.role)=='string' and packet.role or 'PLAYER'
  rt.maxPlayers = tonumber(packet.max_players) or cfg.playerLimit
  rt.connectedAt = nowMs()
  rt.lastError = nil
  rt.lastDisconnectReason = nil
  rt.peers = {}
  rt.peerRoles = {}
  rt.peerOrder = {}
  rt.lastPeerState = nil
  rt.pendingPeerStates = {}
  rt.trafficSeen = {}
  rt.checkpoint = type(packet.checkpoint)=='table' and packet.checkpoint or nil
  rt.spawnPoint = type(packet.spawn_point)=='table' and packet.spawn_point or nil
  rt.pendingPings = {}
  rt.helloAttempts = 0
  rt.nextHelloAt = 0

  if type(packet.players) == 'table' then
    for _, peer in ipairs(packet.players) do
      if type(peer) == 'table' and type(peer.player_id) == 'string' then
        addPeer(peer.player_id, peer.nickname, peer.role)
      end
    end
  end

  logMsg('I', string.format('WELCOME: player_id=%s room=%s peers=%d',
    rt.playerId, tostring(packet.room or cfg.room), peerCount()))

  -- Immediate heartbeat: confirms the return path and gives an RTT sample.
  sendPing()
end

local function handlePeerJoined(packet)
  if rt.state ~= 'connected' then return end
  local playerId = packet.player_id
  if type(playerId) ~= 'string' or playerId == '' then
    stats.invalidPackets = stats.invalidPackets + 1
    return
  end
  local nickname = tostring(packet.nickname or '?')
  addPeer(playerId, nickname, packet.role)
  stats.peerJoined = stats.peerJoined + 1
  logMsg('I', string.format('PEER_JOINED: %s (%s)', nickname, playerId))
end

local function handlePeerLeft(packet)
  if rt.state ~= 'connected' then return end
  local playerId = packet.player_id
  if type(playerId) ~= 'string' then
    stats.invalidPackets = stats.invalidPackets + 1
    return
  end
  local nickname = rt.peers[playerId] or tostring(packet.nickname or '?')
  removePeer(playerId)
  local prefix='traffic:'..playerId..':'
  for key in pairs(rt.trafficSeen) do
    if key:sub(1,#prefix)==prefix then
      rt.trafficSeen[key]=nil
      rt.pendingPeerStates[key]=nil
    end
  end
  stats.peerLeft = stats.peerLeft + 1
  logMsg('I', string.format('PEER_LEFT: %s (%s), reason=%s',
    nickname, playerId, tostring(packet.reason or '?')))
end

local function handleRoleChanged(packet)
  if rt.state ~= 'connected' or type(packet.player_id) ~= 'string' or
    type(packet.role) ~= 'string' then return end
  if packet.player_id == rt.playerId then
    rt.role = packet.role
  elseif rt.peers[packet.player_id] then
    rt.peerRoles[packet.player_id] = packet.role
  end
end

local function handlePong(packet)
  if rt.state ~= 'connected' then return end
  stats.pongsReceived = stats.pongsReceived + 1
  rt.lastPongAt = nowMs()
  local seq = tonumber(packet.seq)
  local sentAt = seq and rt.pendingPings[seq] or nil
  if sentAt then
    local rtt = nowMs() - sentAt
    if rtt >= 0 then
      rt.rttMs = rtt
      if rt.rttAvgMs ~= nil then
        local variation = math.abs(rtt - rt.rttAvgMs)
        rt.jitterMs = rt.jitterMs and (rt.jitterMs*0.8 + variation*0.2) or variation
      end
      if rt.rttAvgMs == nil then
        rt.rttAvgMs = rtt
      else
        rt.rttAvgMs = rt.rttAvgMs * 0.8 + rtt * 0.2
      end
    end
    rt.pendingPings[seq] = nil
    logMsg('D', string.format('PONG seq=%s rtt=%dms', tostring(seq), rt.rttMs or -1))
  end
end

local function handlePeerState(packet)
  if rt.state ~= 'connected' then return end
  if type(packet.state) ~= 'table' then
    stats.invalidPackets = stats.invalidPackets + 1
    return
  end
  local playerId = packet.player_id
  local nickname = playerId and rt.peers[playerId] or nil
  if not nickname then
    stats.invalidPackets = stats.invalidPackets + 1
    return
  end
  local snapshot = {
    player_id = playerId,
    nickname = nickname,
    seq = packet.seq,
    client_time = packet.client_time,
    server_time = packet.server_time,
    state = packet.state,
    received_at = sessionMs(),
  }
  rt.lastPeerState = snapshot
  rt.pendingPeerStates[playerId] = snapshot
  stats.statesReceived = stats.statesReceived + 1
  -- Snapshots arrive 25 times per second; logging each one stalls the game.
end

local function handleTrafficState(packet)
  if rt.state ~= 'connected' or type(packet.state) ~= 'table' or
    type(packet.player_id) ~= 'string' or not rt.peers[packet.player_id] or
    type(packet.traffic_id) ~= 'string' or
    not packet.traffic_id:match('^[A-Z0-9]+$') then return end
  local key='traffic:'..packet.player_id..':'..packet.traffic_id
  rt.trafficSeen[key]=nowMs()
  rt.pendingPeerStates[key]={player_id=key,nickname='Traffic '..packet.traffic_id,
    seq=packet.seq,state=packet.state,server_time=packet.server_time}
end

local function handleQuick(packet)
  local code=tonumber(packet.code)
  if rt.state~='connected' or type(packet.player_id)~='string' or
    not rt.peers[packet.player_id] or not code or code~=math.floor(code) or
    code<1 or code>6 then return end
  rt.lastQuick={nickname=rt.peers[packet.player_id],code=code,at=nowMs()}
end

local function handleTrafficClear(packet)
  if rt.state~='connected' or type(packet.player_id)~='string' or
    not rt.peers[packet.player_id] then return end
  local prefix='traffic:'..packet.player_id..':'
  for key in pairs(rt.trafficSeen) do
    if key:sub(1,#prefix)==prefix then
      rt.trafficSeen[key]=nil
      rt.pendingPeerStates[key]=nil
    end
  end
end

local function handleMarker(packet)
  if rt.state~='connected' or type(packet.player_id)~='string' or
    not rt.peers[packet.player_id] or type(packet.position)~='table' or
    #packet.position~=3 then return end
  for i=1,3 do
    local value=packet.position[i]
    if type(value)~='number' or value~=value or math.abs(value)>1000000 then return end
  end
  rt.sharedMarker={nickname=rt.peers[packet.player_id],position=packet.position,
    label=tostring(packet.label or 'Waypoint'),at=nowMs()}
end

local function handleTimeOfDay(packet)
  if rt.state~='connected' or type(packet.player_id)~='string' or
    rt.peerRoles[packet.player_id]~='HOST' or type(packet.value)~='table' then return end
  local time=tonumber(packet.value.time)
  if not time or time<0 or time>1 then return end
  rt.pendingTimeOfDay=packet.value
end

local function handleGroupTeleport(packet)
  if rt.state~='connected' or type(packet.player_id)~='string' or
    rt.peerRoles[packet.player_id]~='HOST' or type(packet.pose)~='table' then return end
  rt.pendingGroupTeleport=packet.pose
end

local function handleServerError(packet)
  local message = tostring(packet.message or 'unknown server error')
  stats.serverErrors = stats.serverErrors + 1
  failConnection('server error: ' .. message, rt.state == 'connected')
end

local function handlePacket(packet)
  local kind = packet.type
  if type(kind) ~= 'string' then
    stats.invalidPackets = stats.invalidPackets + 1
    return
  end
  rt.lastPacketType = kind

  if kind == 'WELCOME' then
    handleWelcome(packet)
  elseif kind == 'PEER_JOINED' then
    handlePeerJoined(packet)
  elseif kind == 'PEER_LEFT' then
    handlePeerLeft(packet)
  elseif kind == 'ROLE_CHANGED' then
    handleRoleChanged(packet)
  elseif kind == 'PONG' then
    handlePong(packet)
  elseif kind == 'PEER_STATE' then
    handlePeerState(packet)
  elseif kind == 'TRAFFIC_STATE' then
    handleTrafficState(packet)
  elseif kind == 'QUICK' then
    handleQuick(packet)
  elseif kind == 'TRAFFIC_CLEAR' then
    handleTrafficClear(packet)
  elseif kind == 'MARKER' then
    handleMarker(packet)
  elseif kind == 'TIME_OF_DAY' then
    handleTimeOfDay(packet)
  elseif kind == 'GROUP_TELEPORT' then
    handleGroupTeleport(packet)
  elseif kind == 'SPAWN_POINT' then
    if rt.state=='connected' and type(packet.pose)=='table' and
      rt.peerRoles[packet.player_id]=='HOST' then rt.spawnPoint=packet.pose end
  elseif kind == 'CHECKPOINT' then
    if rt.state=='connected' and type(packet.checkpoint)=='table' then rt.checkpoint=packet.checkpoint end
  elseif kind == 'CHECKPOINT_HIT' then
    if rt.state=='connected' and rt.checkpoint and packet.id==rt.checkpoint.id then
      rt.checkpoint.lastHit=rt.peers[packet.player_id] or packet.player_id
      if type(rt.checkpoint.hits)~='table' then rt.checkpoint.hits={} end
      local known=false
      for _,id in ipairs(rt.checkpoint.hits) do if id==packet.player_id then known=true; break end end
      if not known then rt.checkpoint.hits[#rt.checkpoint.hits+1]=packet.player_id end
    end
  elseif kind == 'ERROR' then
    handleServerError(packet)
  else
    stats.invalidPackets = stats.invalidPackets + 1
    logMsg('D', 'unknown packet type: ' .. kind)
  end
end

-- ---------------------------------------------------------------------------
-- Main update (called by the extension system every frame)
-- ---------------------------------------------------------------------------

local function update()
  if not rt.sock then return end

  local receivedThisFrame = 0
  while rt.sock and receivedThisFrame < MAX_RX_PER_UPDATE do
    local okReceive, data, receiveErr = pcall(function()
      return rt.sock:receive(MAX_PACKET_BYTES)
    end)

    if not okReceive then
      failConnection('receive failed: ' .. tostring(data), false)
      return
    end

    if data then
      receivedThisFrame = receivedThisFrame + 1
      stats.packetsReceived = stats.packetsReceived + 1
      stats.bytesReceived = stats.bytesReceived + #data
      rt.lastRxAt = nowMs()

      local okDecode, packet = pcall(jsonDecode, data)
      if okDecode and type(packet) == 'table' then
        local okHandle, handleErr = pcall(handlePacket, packet)
        if not okHandle then
          stats.internalErrors = stats.internalErrors + 1
          logMsg('E', 'packet handler error: ' .. tostring(handleErr))
        end
      else
        stats.invalidPackets = stats.invalidPackets + 1
        logMsg('W', 'invalid packet received (' .. tostring(#data) .. ' bytes)')
      end
    elseif receiveErr == 'timeout' or receiveErr == 'wantread' or receiveErr == 'would block' then
      break
    else
      stats.receiveErrors = stats.receiveErrors + 1
      local t = nowMs()
      if rt.lastReceiveError ~= tostring(receiveErr) or (t - rt.lastReceiveErrorAt) > 5000 then
        rt.lastReceiveError = tostring(receiveErr)
        rt.lastReceiveErrorAt = t
        rt.lastError = 'receive: ' .. tostring(receiveErr)
        rememberError(rt.lastError)
        logMsg('W', rt.lastError)
      end
      if receiveErr == 'closed' then
        failConnection('socket closed while receiving', false)
        return
      end
      break
    end
  end

  if not rt.sock then return end

  local t = nowMs()

  if rt.state == 'connecting' then
    if (t - rt.connectStartedAt) >= HELLO_TIMEOUT_MS then
      failConnection(string.format('WELCOME timeout after %.1fs (%s:%d)',
        HELLO_TIMEOUT_MS / 1000, cfg.host, cfg.port), true)
      return
    end
    if t >= rt.nextHelloAt and rt.helloAttempts < MAX_HELLO_ATTEMPTS then
      sendHello()
    end
    return
  end

  if rt.state ~= 'connected' then return end

  if t >= rt.nextPingAt then
    sendPing()
    if not rt.sock then return end
  end

  if rt.lastRxAt > 0 and (t - rt.lastRxAt) > cfg.serverTimeoutMs then
    failConnection(string.format('server timeout: no packets for %.1fs',
      cfg.serverTimeoutMs / 1000), true)
    return
  end

  -- Автоматическая отправка состояния
  if M.autoUpdate and t >= nextAutoUpdateAt then
    logMsg('D', 'Triggering auto-update')
    nextAutoUpdateAt = t + (AUTO_UPDATE_INTERVAL * 1000)
    M.sendRealState()
  end

  for seq, sentAt in pairs(rt.pendingPings) do
    if (t - sentAt) > PING_EXPIRE_MS then
      rt.pendingPings[seq] = nil
      stats.pingsLost = stats.pingsLost + 1
    end
  end
end

-- ---------------------------------------------------------------------------
-- Public API
-- ---------------------------------------------------------------------------

function M.configure(host, port, room, nick, playerLimit, password)
  if type(host) == 'table' then
    local options = host
    host = options.host
    port = options.port
    room = options.room
    nick = options.nickname or options.nick
    playerLimit = options.playerLimit
    password = options.password
  end

  if rt.state == 'connected' or rt.state == 'connecting' then
    return false, 'disconnect before configure()'
  end
  if rt.sock then
    closeSocket()
  end

  local newHost = host ~= nil and trim(host) or cfg.host
  local newPort = port ~= nil and tonumber(port) or cfg.port
  local newRoom = room ~= nil and string.upper(trim(room)) or cfg.room
  local newNick = nick ~= nil and trim(nick) or cfg.nickname
  local newPlayerLimit = playerLimit ~= nil and tonumber(playerLimit) or cfg.playerLimit
  local newPassword = password ~= nil and tostring(password) or cfg.password

  if newHost == '' then
    return false, 'host must not be empty'
  end
  if newHost:find('%s') then
    return false, 'host must not contain whitespace'
  end
  if newPort == nil or newPort ~= math.floor(newPort) or newPort < 1 or newPort > 65535 then
    return false, 'port must be an integer in 1..65535'
  end
  if newRoom == '' or #newRoom > MAX_ROOM_LEN or not newRoom:match('^[A-Z0-9]+$') then
    return false, 'room must be 1-16 ASCII letters or digits'
  end
  if newNick == '' or #newNick > MAX_NICK_BYTES then
    return false, 'nickname must be 1-24 bytes'
  end
  if newNick:find('%c') then
    return false, 'nickname must not contain control characters'
  end
  if newPlayerLimit == nil or newPlayerLimit ~= math.floor(newPlayerLimit) or newPlayerLimit < 2 or newPlayerLimit > 10 then
    return false, 'player limit must be in 2..10'
  end
  if #newPassword > 32 or newPassword:find('%c') then
    return false, 'invalid room password'
  end

  cfg.host = newHost
  cfg.port = newPort
  cfg.room = newRoom
  cfg.nickname = newNick
  cfg.playerLimit = newPlayerLimit
  cfg.password = newPassword
  rt.lastError = nil
  rt.lastDisconnectReason = nil
  if rt.state == 'error' then
    rt.state = 'disconnected'
  end

  logMsg('I', string.format('configured: %s:%d room=%s nick=%s',
    cfg.host, cfg.port, cfg.room, cfg.nickname))
  return true
end

function M.getConfig()
  return {
    host = cfg.host,
    port = cfg.port,
    room = cfg.room,
    nickname = cfg.nickname,
    serverTimeoutMs = cfg.serverTimeoutMs,
  }
end

function M.setConnectionTimeout(milliseconds)
  local value=tonumber(milliseconds)
  if not value or value~=math.floor(value) or value<3000 or value>30000 then
    return false,'invalid timeout'
  end
  cfg.serverTimeoutMs=value
  return true
end

function M.connect()
  if rt.state == 'connected' or rt.state == 'connecting' then
    return false, 'already ' .. rt.state
  end
  if not socket then
    rt.state = 'error'
    rt.lastError = 'LuaSocket is not available in this environment'
    rememberError(rt.lastError)
    logMsg('E', rt.lastError)
    return false, rt.lastError
  end

  closeSocket()
  resetStats()

  rt.state = 'connecting'
  rt.playerId = nil
  rt.role = nil
  rt.maxPlayers = nil
  rt.peers = {}
  rt.peerRoles = {}
  rt.peerOrder = {}
  rt.lastPeerState = nil
  rt.pendingPeerStates = {}
  rt.trafficSeen = {}
  clearSessionEvents()
  rt.lastError = nil
  rt.lastDisconnectReason = nil
  rt.lastPacketType = nil
  rt.lastRxAt = 0
  rt.lastTxAt = 0
  rt.lastPongAt = 0
  rt.lastReceiveError = nil
  rt.lastReceiveErrorAt = 0
  rt.connectStartedAt = nowMs()
  rt.connectedAt = 0
  rt.nextHelloAt = 0
  rt.helloAttempts = 0
  rt.nextPingAt = 0
  rt.pingSeq = 0
  rt.stateSeq = 0
  rt.pendingPings = {}
  rt.rttMs = nil
  rt.rttAvgMs = nil
  rt.jitterMs = nil

  local okUdp, sock, udpErr = pcall(socket.udp)
  if not okUdp or not sock then
    local message = 'socket.udp() failed: ' .. tostring(okUdp and udpErr or sock)
    rt.state = 'error'
    rt.lastError = message
    rememberError(message)
    logMsg('E', message)
    return false, message
  end

  local okTimeout, timeoutResult, timeoutErr = pcall(function() return sock:settimeout(0) end)
  if not okTimeout or not timeoutResult then
    pcall(function() sock:close() end)
    local message = 'settimeout(0) failed: ' ..
      tostring(okTimeout and (timeoutErr or timeoutResult) or timeoutResult)
    rt.state = 'error'
    rt.lastError = message
    rememberError(message)
    logMsg('E', message)
    return false, message
  end

  local okPeer, peerResult, peerErr = pcall(function()
    return sock:setpeername(cfg.host, cfg.port)
  end)
  if not okPeer or not peerResult then
    pcall(function() sock:close() end)
    local message = string.format('setpeername(%s:%d) failed: %s',
      cfg.host, cfg.port, tostring(okPeer and peerErr or peerResult))
    rt.state = 'error'
    rt.lastError = message
    rememberError(message)
    logMsg('E', message)
    return false, message
  end

  rt.sock = sock
  logMsg('I', string.format('connecting to %s:%d room=%s nick=%s',
    cfg.host, cfg.port, cfg.room, cfg.nickname))

  if not sendHello() then
    return false, rt.lastError or 'HELLO failed'
  end
  return true
end

function M.disconnect()
  local previousState = rt.state
  if (previousState == 'connected' or previousState == 'connecting') and rt.sock then
    sendPacket({ type = 'LEAVE' })
  end
  closeSocket()

  if previousState ~= 'error' then
    rt.lastError = nil
  end
  rt.state = 'disconnected'
  rt.playerId = nil
  rt.role = nil
  rt.maxPlayers = nil
  rt.peers = {}
  rt.peerRoles = {}
  rt.peerOrder = {}
  rt.lastPeerState = nil
  rt.pendingPeerStates = {}
  rt.trafficSeen = {}
  clearSessionEvents()
  rt.pendingPings = {}
  rt.nextPingAt = 0
  rt.nextHelloAt = 0
  rt.lastDisconnectReason = 'user'
  logMsg('I', string.format('disconnected (previous state: %s)', previousState))
  return true
end

function M.isConnected()
  return rt.state == 'connected'
end

function M.sendState(state)
  if rt.state ~= 'connected' then
    return false, 'not connected (state=' .. tostring(rt.state) .. ')'
  end
  if type(state) ~= 'table' then
    return false, 'state must be a table'
  end

  rt.stateSeq = rt.stateSeq + 1
  local ok, err = sendPacket({
    type = 'STATE',
    seq = rt.stateSeq,
    client_time = sessionMs(),
    state = state,
  })
  if not ok then
    return false, err
  end
  stats.statesSent = stats.statesSent + 1
  return true
end

function M.sendTrafficState(trafficId,state)
  if rt.state~='connected' or rt.role~='HOST' then return false,'host only' end
  if type(trafficId)~='string' or not trafficId:match('^[A-Z0-9]+$') or
    #trafficId>12 or type(state)~='table' then return false,'invalid traffic' end
  rt.stateSeq=rt.stateSeq+1
  return sendPacket({type='TRAFFIC_STATE',traffic_id=trafficId,
    seq=rt.stateSeq,state=state})
end

function M.sendQuick(code)
  code=tonumber(code)
  if not code or code~=math.floor(code) or code<1 or code>6 then return false,'invalid code' end
  if rt.state~='connected' then return false,'offline' end
  return sendPacket({type='QUICK',code=code})
end

function M.clearTraffic()
  if rt.state~='connected' or rt.role~='HOST' then return false,'host only' end
  return sendPacket({type='TRAFFIC_CLEAR'})
end

function M.sendMarker(position,label)
  if rt.state~='connected' or type(position)~='table' or #position~=3 then return false,'invalid marker' end
  for i=1,3 do
    if type(position[i])~='number' or position[i]~=position[i] or
      math.abs(position[i])>1000000 then return false,'invalid marker' end
  end
  label=tostring(label or 'Waypoint')
  if #label>24 or label:find('%c') then return false,'invalid label' end
  local ok,err=sendPacket({type='MARKER',position=position,label=label})
  if ok then rt.sharedMarker={nickname=cfg.nickname,position=position,label=label,at=nowMs()} end
  return ok,err
end

function M.sendTimeOfDay(value)
  if rt.state~='connected' or rt.role~='HOST' or type(value)~='table' then return false,'host only' end
  local time=tonumber(value.time)
  if not time or time<0 or time>1 then return false,'invalid time' end
  return sendPacket({type='TIME_OF_DAY',value=value})
end

function M.takeTimeOfDay()
  local value=rt.pendingTimeOfDay
  rt.pendingTimeOfDay=nil
  return value
end

function M.sendGroupTeleport(pose)
  if rt.state~='connected' or rt.role~='HOST' or type(pose)~='table' then return false,'host only' end
  return sendPacket({type='GROUP_TELEPORT',pose=pose})
end

function M.sendSpawnPoint(pose)
  if rt.state~='connected' or rt.role~='HOST' or type(pose)~='table' then return false,'host only' end
  local ok,err=sendPacket({type='SPAWN_POINT',pose=pose})
  if ok then rt.spawnPoint=pose end
  return ok,err
end

function M.getSpawnPoint() return rt.spawnPoint end

function M.sendCheckpoint(position)
  if rt.state~='connected' or rt.role~='HOST' or type(position)~='table' or #position~=3 then return false,'host only' end
  return sendPacket({type='CHECKPOINT',position=position})
end

function M.sendCheckpointHit(id)
  if rt.state~='connected' or type(id)~='string' then return false,'offline' end
  return sendPacket({type='CHECKPOINT_HIT',id=id})
end

function M.getCheckpoint() return rt.checkpoint end

function M.takeGroupTeleport()
  local pose=rt.pendingGroupTeleport
  rt.pendingGroupTeleport=nil
  return pose
end

function M.sendTestState(overrides)
  local state = {
    vehicle = 'etk800',
    position = { 1.0, 2.0, 3.0 },
    rotation = { 0.0, 0.0, 0.0, 1.0 },
    velocity = { 4.0, 0.0, 0.0 },
  }
  if type(overrides) == 'table' then
    for key, value in pairs(overrides) do
      state[key] = value
    end
  end

  local ok, err = M.sendState(state)
  if ok then
    logMsg('I', string.format('STATE sent: seq=%d pos=%s rot=%s vel=%s',
      rt.stateSeq, fmtVec(state.position), fmtVec(state.rotation), fmtVec(state.velocity)))
  else
    logMsg('W', 'STATE not sent: ' .. tostring(err))
  end
  return ok, err
end

function M.sendRealState()
  local data = getRealVehicleData()
  if not data then
    logMsg('W', 'Could not get vehicle data')
    return false, 'no vehicle'
  end

  local ok, err = M.sendState(data)
  if ok then
    logMsg('I', string.format('REAL STATE sent: pos=%s', fmtVec(data.position)))
  else
    logMsg('W', 'REAL STATE not sent: ' .. tostring(err))
  end
  return ok, err
end

function M.getLastPeerState()
  return rt.lastPeerState
end

function M.takePeerStates()
  local pending = rt.pendingPeerStates
  rt.pendingPeerStates = {}
  return pending
end

function M.getPeers()
  local result = {}
  for _, id in ipairs(rt.peerOrder) do
    result[id] = rt.peers[id]
  end
  local now=nowMs()
  for id,seen in pairs(rt.trafficSeen) do
    if now-seen<8000 then result[id]='Traffic'
    else rt.trafficSeen[id]=nil end
  end
  return result
end

function M.getPeerDetails()
  local result = {}
  for _, id in ipairs(rt.peerOrder) do
    result[#result+1] = {id=id,nickname=rt.peers[id],role=rt.peerRoles[id]}
  end
  return result
end

function M.nowSeconds()
  return sessionMs()/1000
end

function M.status(verbose)
  local peers = {}
  for _, playerId in ipairs(rt.peerOrder) do
    local nickname = rt.peers[playerId]
    if nickname then
      peers[#peers + 1] = string.format('%s (%s)', nickname, playerId)
    end
  end

  local info = {
    version = M.version,
    protocol_version = PROTOCOL_VERSION,
    state = rt.state,
    connected = (rt.state == 'connected'),
    host = cfg.host,
    port = cfg.port,
    room = cfg.room,
    nickname = cfg.nickname,
    player_id = rt.playerId,
    role = rt.role,
    max_players = rt.maxPlayers or cfg.playerLimit,
    peer_details = M.getPeerDetails(),
    last_quick = rt.lastQuick and nowMs()-rt.lastQuick.at<6000 and rt.lastQuick or nil,
    marker = rt.sharedMarker and nowMs()-rt.sharedMarker.at<30000 and rt.sharedMarker or nil,
    peers = peers,
    peer_count = #peers,
    rtt_ms = rt.rttMs,
    rtt_avg_ms = rt.rttAvgMs and math.floor(rt.rttAvgMs + 0.5) or nil,
    jitter_ms = rt.jitterMs and math.floor(rt.jitterMs + 0.5) or nil,
    packet_loss_pct = stats.pingsLost + stats.pongsReceived > 0 and
      math.floor(stats.pingsLost*100/(stats.pingsLost+stats.pongsReceived)+0.5) or 0,
    session_seconds = rt.state == 'connected' and
      math.floor(math.max(0,nowMs()-rt.connectedAt)/1000) or 0,
    packets_sent = stats.packetsSent,
    packets_received = stats.packetsReceived,
    bytes_sent = stats.bytesSent,
    bytes_received = stats.bytesReceived,
    pings_sent = stats.pingsSent,
    pongs_received = stats.pongsReceived,
    states_sent = stats.statesSent,
    states_received = stats.statesReceived,
    peer_joined = stats.peerJoined,
    peer_left = stats.peerLeft,
    invalid_packets = stats.invalidPackets,
    send_errors = stats.sendErrors,
    receive_errors = stats.receiveErrors,
    server_errors = stats.serverErrors,
    internal_errors = stats.internalErrors,
    last_error = rt.lastError,
    recent_errors = rt.recentErrors,
    last_packet_type = rt.lastPacketType,
    last_rx_ms_ago = rt.lastRxAt > 0 and (nowMs() - rt.lastRxAt) or nil,
    last_peer_state = rt.lastPeerState,
  }

  if verbose ~= false then
    local lines = {
      '===== LegacyMP v' .. M.version .. ' =====',
      string.format('state: %s', info.state),
      string.format('endpoint: %s:%d  room: %s  nickname: %s', info.host, info.port, info.room, info.nickname),
      string.format('player_id: %s  peers: %d', tostring(info.player_id or '-'), info.peer_count),
    }
    if #peers > 0 then
      lines[#lines + 1] = 'peer list: ' .. table.concat(peers, ', ')
    end
    lines[#lines + 1] = string.format(
      'packets: sent=%d recv=%d bytes_out=%d bytes_in=%d',
      info.packets_sent, info.packets_received, info.bytes_sent, info.bytes_received)
    local rttText = info.rtt_ms and (tostring(info.rtt_ms) .. 'ms') or 'n/a'
    local rttAvgText = info.rtt_avg_ms and (tostring(info.rtt_avg_ms) .. 'ms') or 'n/a'
    lines[#lines + 1] = string.format(
      'heartbeat: pings=%d pongs=%d rtt=%s avg=%s',
      info.pings_sent, info.pongs_received, rttText, rttAvgText)
    lines[#lines + 1] = string.format(
      'states: sent=%d recv=%d  peers joined=%d left=%d',
      info.states_sent, info.states_received, info.peer_joined, info.peer_left)
    lines[#lines + 1] = string.format(
      'errors: invalid=%d send=%d receive=%d server=%d internal=%d',
      info.invalid_packets, info.send_errors, info.receive_errors,
      info.server_errors, info.internal_errors)
    lines[#lines + 1] = string.format(
      'last: packet=%s rx_ago=%sms error=%s',
      tostring(info.last_packet_type or '-'),
      tostring(info.last_rx_ms_ago or '-'),
      tostring(info.last_error or 'none'))
    lines[#lines + 1] = 'last_peer_state: ' .. fmtPeerState(info.last_peer_state)

    local text = table.concat(lines, '\n')
    pcall(print, text)
    local logFn = rawget(_G, 'log')
    if type(logFn) == 'function' then
      pcall(logFn, 'I', LOG_TAG, string.format(
        'status: state=%s sent=%d recv=%d peers=%d errors=%d',
        info.state, info.packets_sent, info.packets_received, info.peer_count,
        info.invalid_packets + info.send_errors + info.receive_errors + info.server_errors + info.internal_errors))
    end
  end

  return info
end

-- ---------------------------------------------------------------------------
-- Extension lifecycle
-- ---------------------------------------------------------------------------

function M.onExtensionLoaded()
  if socket then
    logMsg('I', string.format('LegacyMP v%s loaded (protocol v%d, LuaSocket OK)',
      M.version, PROTOCOL_VERSION))
  else
    logMsg('E', string.format('LegacyMP v%s loaded, but LuaSocket is unavailable',
      M.version))
  end
  pcall(print, '[LegacyMP] transport ready')
  return true
end

function M.onExtensionUnloaded()
  local previousState = rt.state
  if (previousState == 'connected' or previousState == 'connecting') and rt.sock then
    local ok, payload = pcall(jsonEncode, { type = 'LEAVE' })
    if ok and type(payload) == 'string' then
      pcall(function() rt.sock:send(payload) end)
    end
  end
  closeSocket()
  rt.state = 'disconnected'
  rt.playerId = nil
  rt.role = nil
  rt.maxPlayers = nil
  rt.peers = {}
  rt.peerRoles = {}
  rt.peerOrder = {}
  rt.lastPeerState = nil
  rt.pendingPeerStates = {}
  rt.trafficSeen = {}
  rt.pendingPings = {}
  rt.nextPingAt = 0
  rt.nextHelloAt = 0
  rt.lastDisconnectReason = 'extension unloaded'
  logMsg('I', 'extension unloaded; socket closed')
end

function M.onUpdate(dt)
  local ok, err = pcall(update)
  if not ok then
    stats.internalErrors = stats.internalErrors + 1
    local message = 'onUpdate error: ' .. tostring(err)
    rt.lastError = message
    if not rt.sock then rememberError(message) end
    logMsg('E', message)
    if rt.sock then
      failConnection(message, false)
    end
  end
end

return M
