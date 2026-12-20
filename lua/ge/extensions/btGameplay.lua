-- LegacyMP gameplay bridge for BeamNG.drive 0.14.0.5.
local M = {}
local remote = require('btRemoteVehicles')
local traffic = require('btTraffic')
local damage = require('btDamage')
local statistics = require('btStatistics')
local actions = require('btSessionActions')
local nameplates = require('btNameplates')
local sessionStore = require('btSessionStore')
local diagnostics = require('btDiagnostics')
local CONFIG_FILE = 'settings/legacyMP.json'
local sendInterval = 1/25
local inputInterval = 0.10
local statusInterval = 0.50
local snapMeters = 5
local spawnGap = 5
local showNames=true
local nameplateDistance=100
local uiTheme='Dark'
local accentHex='#E9430A'
local interpolation = 0.10
local maxExtrapolation = 0.10
local cfg = {host='127.0.0.1',port=27015,room='LEGACY',nickname='Player',playerLimit=10,
  password='',autoConnect=false,autoReconnect=true,showRemoteVehicles=true}
local clock,sendTimer,inputTimer,damageTimer,statusTimer,reconnectAt = 0,0,0,0,0,0
local displayHost=nil
local displayPort=nil
local ownInput = {0,0,0,0,0,0}
local ownElectrics = {0,0,0,0,0,0}
local ownBroken = {}
local ownNodes = {}
local ownDeformed = {}
local ownId,ownGeneration = nil,0
local previousMotion=nil
local timeSyncTimer=0
local lastMarkerAt=nil
local markerActive=false
local initialConnectPending=false
local reconnectCount=0
local convoyLeaderId=nil
local reconnectInterval=5
local reconnectAttempts=8
local lastCheckpointId=nil
local lastCheckpointHitAttempt=-10
local ownPing=nil
local ghostMode=false
local configuredOpacity=100
local ghostRefresh=0
local ghostOwnId=nil

local function net() return rawget(_G,'btNetwork') end
local function finite(value) return type(value)=='number' and value==value and value>-1000000 and value<1000000 end
local function clamp(value,low,high) return math.max(low,math.min(high,value)) end
local function safeName(value)
  return type(value)=='string' and #value>0 and #value<65 and value:match('^[%w_%-]+$')~=nil
end
local function saveConfig()
  local saved=jsonReadFile(CONFIG_FILE)
  if type(saved)~='table' then saved={} end
  for key,value in pairs(cfg) do saved[key]=value end
  pcall(jsonWriteFile,CONFIG_FILE,saved,true)
end
local function publishStatus()
  local network=net()
  local s=network and network.status(false) or {state='unavailable',peer_count=0,peers={}}
  ownPing=s.rtt_ms
  local mine=be and be:getPlayerVehicle(0)
  local usage=statistics.status()
  local peerNames=network and network.getPeers and network.getPeers() or {}
  if convoyLeaderId and not peerNames[convoyLeaderId] then convoyLeaderId=nil end
  local markerDistance=nil
  local checkpointDistance=nil
  local checkpoint=network and network.getCheckpoint and network.getCheckpoint()
  if s.marker and mine then
    local p=mine:getPosition()
    local q=s.marker.position
    if p and type(q)=='table' and #q==3 then
      markerDistance=math.floor(math.sqrt((p.x-q[1])^2+(p.y-q[2])^2+(p.z-q[3])^2)+0.5)
    end
  end
  if checkpoint and mine and type(checkpoint.position)=='table' and #checkpoint.position==3 then
    local p=mine:getPosition()
    local q=checkpoint.position
    if p then checkpointDistance=math.floor(math.sqrt((p.x-q[1])^2+(p.y-q[2])^2+(p.z-q[3])^2)+0.5) end
  end
  guihooks.trigger('LMPStatus',{
    state=s.state,host=displayHost or cfg.host,port=displayPort or cfg.port,room=cfg.room,nickname=cfg.nickname,
    uiTheme=uiTheme,accentHex=accentHex,ghostMode=ghostMode,
    peers=s.peers or {},peerDetails=s.peer_details or {},role=s.role,
    peerCount=s.peer_count or 0,maxPlayers=s.max_players or cfg.playerLimit,
    rtt=s.rtt_ms,jitter=s.jitter_ms,loss=s.packet_loss_pct,
    networkRate=math.floor(1/sendInterval+0.5),
    sessionSeconds=s.session_seconds,
    totalSeconds=usage.totalSeconds,sessionMeters=usage.sessionMeters,
    totalMeters=usage.totalMeters,
    quick=s.last_quick,
    convoyLeader=convoyLeaderId and peerNames[convoyLeaderId] or nil,
    marker=s.marker,markerDistance=markerDistance,
    hostSpawn=network and network.getSpawnPoint and network.getSpawnPoint() or nil,
    checkpoint=checkpoint,checkpointDistance=checkpointDistance,
    error=s.last_error,vehicles=remote.summary(mine),trafficCount=traffic.count(),
    assetErrors=remote.assetErrors(),
    packetsSent=s.packets_sent,packetsReceived=s.packets_received,
    bytesSent=s.bytes_sent,bytesReceived=s.bytes_received
  })
end

function M.configure(options)
  if type(options)~='table' then return false,'invalid configuration' end
  local host=tostring(options.host or cfg.host)
  local port=tonumber(options.port or cfg.port)
  local room=tostring(options.room or cfg.room):upper()
  local nickname=tostring(options.nickname or cfg.nickname)
  local playerLimit=tonumber(options.playerLimit or cfg.playerLimit)
  local password=tostring(options.password or cfg.password)
  if #host<1 or #host>100 or host:find('[^%w%.:%-]') then return false,'invalid server address' end
  if not port or port~=math.floor(port) or port<1 or port>65535 then return false,'invalid port' end
  if #room<1 or #room>16 or not room:match('^[A-Z0-9]+$') then return false,'invalid room' end
  if #nickname<1 or #nickname>24 or nickname:find('%c') then return false,'invalid nickname' end
  if not playerLimit or playerLimit~=math.floor(playerLimit) or playerLimit<2 or playerLimit>10 then return false,'invalid player limit' end
  if #password>32 or password:find('%c') then return false,'invalid room password' end
  local network=net()
  if not network then return false,'network unavailable' end
  local current=network.status(false)
  if current.state=='connected' or current.state=='connecting' then network.disconnect() end
  local ok,err=network.configure(host,port,room,nickname,playerLimit,password)
  if not ok then return false,err end
  cfg={host=host,port=port,room=room,nickname=nickname,playerLimit=playerLimit,
    password=password,autoConnect=options.autoConnect~=false,
    autoReconnect=options.autoReconnect~=false,showRemoteVehicles=options.showRemoteVehicles~=false}
  remote.clear()
  saveConfig()
  publishStatus()
  return true
end

function M.connect()
  local network=net()
  if not network then return false,'network unavailable' end
  local state=network.status(false)
  if state.state=='error' then
    local ok,err=network.configure(cfg.host,cfg.port,cfg.room,cfg.nickname,cfg.playerLimit,cfg.password)
    if not ok then return false,err end
  end
  cfg.autoConnect=true
  initialConnectPending=false
  saveConfig()
  reconnectAt=clock+3
  local ok,err=network.connect()
  publishStatus()
  return ok,err
end

function M.reconnect()
  local network=net()
  if not network then return false,'network unavailable' end
  network.disconnect()
  remote.clear()
  reconnectCount=0
  return M.connect()
end

function M.applyAndConnect(options)
  local ok,err=M.configure(options)
  if not ok then
    guihooks.trigger('LMPStatus',{state='error',error=err,host=cfg.host,port=cfg.port,
      room=cfg.room,nickname=cfg.nickname,peers={},peerCount=0})
    return false,err
  end
  return M.connect()
end

function M.requestStatus() publishStatus() end

local function applyCollisionMode()
  if not be or not be.setDynamicCollisionEnabled then return false end
  local enabled=not ghostMode
  if not ghostMode and settings and settings.getValue then
    enabled=not settings.getValue('disableDynamicCollision',false)
  end
  return pcall(function() be:setDynamicCollisionEnabled(enabled) end)
end

local function applyOwnOpacity()
  local mine=be and be:getPlayerVehicle(0)
  if not mine or not mine.queueLuaCommand then return end
  mine:queueLuaCommand(string.format(
    'if obj and obj.setMeshNameAlpha then obj:setMeshNameAlpha(%.2f,"",true) end',
    ghostMode and 0.35 or 1))
  ghostOwnId=ghostMode and mine:getID() or nil
end

function M.setGhostMode(enabled)
  if type(enabled)~='boolean' then return false,'Invalid mode' end
  if not be or not be.setDynamicCollisionEnabled then return false,'Collision API unavailable' end
  local previous=ghostMode
  ghostMode=enabled
  if not applyCollisionMode() then
    ghostMode=previous
    return false,'Collision API failed'
  end
  remote.setOpacity(enabled and 35 or configuredOpacity)
  traffic.setOpacity(enabled and 35 or 100)
  applyOwnOpacity()
  publishStatus()
  return true
end

function M.spawnTraffic()
  local ok,err=traffic.spawn(net())
  if not ok then
    guihooks.trigger('LMPStatus',{state='error',error=err})
  end
  return ok,err
end

function M.clearTraffic()
  local network=net()
  if not network or not network.isConnected() or
    network.status(false).role~='HOST' then return false,'Host only' end
  traffic.clear()
  return network.clearTraffic()
end

function M.sendQuick(code)
  local network=net()
  return network and network.sendQuick(code)
end

function M.markHere()
  local mine=be and be:getPlayerVehicle(0)
  local network=net()
  if not mine or not network then return false,'Unavailable' end
  local p=mine:getPosition()
  if not p then return false,'Unavailable' end
  local ok,err=network.sendMarker({p.x,p.y,p.z},'Waypoint')
  if ok then lastMarkerAt=nil end
  return ok,err
end

function M.setCheckpoint()
  local mine=be and be:getPlayerVehicle(0)
  local network=net()
  if not mine or not network then return false,'Unavailable' end
  local p=mine:getPosition()
  if not p or not network.sendCheckpoint then return false,'Unavailable' end
  return network.sendCheckpoint({p.x,p.y,p.z})
end

function M.checkpointHit()
  local network=net()
  local checkpoint=network and network.getCheckpoint and network.getCheckpoint()
  if not checkpoint then return false,'No checkpoint' end
  local ok,err=network.sendCheckpointHit(checkpoint.id)
  if ok then lastCheckpointHitAttempt=clock end
  return ok,err
end

function M.groupTeleport()
  local network=net()
  if not network or network.status(false).role~='HOST' then return false,'Host only' end
  local pose=actions.pose(be and be:getPlayerVehicle(0))
  if not pose then return false,'No vehicle' end
  return network.sendGroupTeleport(pose)
end

function M.setHostSpawn()
  local network=net()
  if not network or not network.isConnected() or
    network.status(false).role~='HOST' then return false,'Host only' end
  local pose=actions.pose(be and be:getPlayerVehicle(0))
  if not pose then return false,'No vehicle' end
  local ok,err=network.sendSpawnPoint(pose)
  publishStatus()
  return ok,err
end

function M.goToHostSpawn()
  local network=net()
  local hostSpawn=network and network.getSpawnPoint and network.getSpawnPoint()
  if not hostSpawn then return false,'No host spawn' end
  local vehicle=be and be:getPlayerVehicle(0)
  if not vehicle then return false,'No vehicle' end
  local state=network and network.status(false)
  return actions.applyGroup(vehicle,hostSpawn,state and state.role or 'PLAYER 2')
end

function M.saveSession()
  local network=net()
  local status=network and network.status(false) or {}
  local players={}
  for _,item in ipairs(remote.summary(be and be:getPlayerVehicle(0))) do
    local latest=remote.latest(item.id)
    if latest then players[#players+1]={id=item.id,nickname=item.nickname,
      model=latest.model,config=latest.config,position=latest.p,
      front=latest.d,up=latest.u} end
  end
  local timeOfDay=nil
  if core_environment and core_environment.getTimeOfDay then
    local ok,value=pcall(core_environment.getTimeOfDay)
    if ok and type(value)=='table' then timeOfDay=value end
  end
  return sessionStore.save(be and be:getPlayerVehicle(0),{
    room=cfg.room,host=cfg.host,port=cfg.port,players=players,timeOfDay=timeOfDay})
end

function M.restoreSession()
  local ok,err,snapshot=sessionStore.restore(be and be:getPlayerVehicle(0))
  if not ok then return false,err end
  local network=net()
  if snapshot and snapshot.room==cfg.room and network and network.isConnected() and
    network.sendGroupTeleport and
    network.status(false).role=='HOST' then
    network.sendGroupTeleport({position=snapshot.position,
      front=snapshot.front,up=snapshot.up})
    if snapshot.timeOfDay and core_environment and core_environment.setTimeOfDay then
      pcall(core_environment.setTimeOfDay,snapshot.timeOfDay)
      if network.sendTimeOfDay then network.sendTimeOfDay(snapshot.timeOfDay) end
    end
  end
  return true
end

function M.refreshVehicles()
  local network=net()
  if not network or not network.isConnected() then return false,'Offline' end
  remote.clear()
  return true
end

function M.followPlayer(playerId)
  local network=net()
  if not network or not network.isConnected() or type(playerId)~='string' or
    not playerId:match('^[a-fA-F0-9]+$') or
    not network.getPeers()[playerId] then return false,'Player unavailable' end
  convoyLeaderId=playerId
  publishStatus()
  return true
end

function M.leaveConvoy()
  convoyLeaderId=nil
  publishStatus()
  return true
end

function M.teleportToPlayer(playerId)
  if type(playerId)~='string' then return false,'Invalid player' end
  local network=net()
  if not network or not network.isConnected() or not network.getPeers()[playerId] or
    playerId:find('^traffic:') then return false,'Player unavailable' end
  local target=remote.latest(playerId)
  local mine=be and be:getPlayerVehicle(0)
  if not target or not mine or remote.isRemoteId(mine:getID()) then return false,'Vehicle unavailable' end
  local p,d,u=target.p,target.d,target.u
  local ok,err=pcall(function()
    local q=quatFromDir(vec3(-d[1],-d[2],-d[3]),vec3(u[1],u[2],u[3]))
    mine:setPositionRotation(p[1]-d[1]*8,p[2]-d[2]*8,p[3]+0.4,q.x,q.y,q.z,q.w)
  end)
  return ok,err
end

function M.disconnect()
  if ghostMode then M.setGhostMode(false) end
  cfg.autoConnect=false
  initialConnectPending=false
  reconnectCount=0
  convoyLeaderId=nil
  saveConfig()
  local network=net()
  if network then diagnostics.write(network.status(false),clock,true) end
  if network then network.disconnect() end
  remote.clear()
  traffic.clear()
  statistics.pause()
  statistics.save()
  if markerActive and core_groundMarkers and core_groundMarkers.setFocus then
    pcall(core_groundMarkers.setFocus,nil)
  end
  markerActive=false
  lastMarkerAt=nil
  publishStatus()
end

function M.onLocalInput(throttle,brake,steering,parkingBrake,gear,damage,lights,fog,horn,hazard,left,right)
  local values={throttle,brake,steering,parkingBrake,gear,damage}
  for i=1,6 do if finite(values[i]) then ownInput[i]=clamp(values[i],-100000,100000) end end
  local states={lights,fog,horn,hazard,left,right}
  for i=1,6 do if finite(states[i]) then ownElectrics[i]=clamp(math.floor(states[i]),0,i==1 and 2 or 1) end end
end

function M.onLocalDamage(vehicleId,broken,nodes,deformed)
  if vehicleId~=ownId then return end
  if damage.valid(broken) then ownBroken=broken end
  if damage.validNodes(nodes) then ownNodes=nodes end
  if damage.validDeformed(deformed) then ownDeformed=deformed end
end

local function requestInput(vehicle)
  vehicle:queueLuaCommand([[if electrics and electrics.values then
    local e=electrics.values
    local function n(x) return type(x)=='number' and x or 0 end
    local function b(x) return (x==true or x==1) and 1 or 0 end
    obj:queueGameEngineLua(string.format('btGameplay.onLocalInput(%.4f,%.4f,%.4f,%.4f,%d,%.1f,%d,%d,%d,%d,%d,%d)',
      n(e.throttle),n(e.brake),n(e.steering_input),n(e.parkingbrake),
      math.floor(n(e.gear)),n(beamstate and beamstate.damage),
      math.floor(n(e.lights_state)),b(e.fog),b(e.horn),b(e.hazard_enabled),
      b(e.signal_left_input),b(e.signal_right_input)))
  end]])
end

local function ownVehicleState(vehicle)
  local position,velocity,front,up=vehicle:getPosition(),vehicle:getVelocity(),
    vehicle:getDirectionVector(),vehicle:getDirectionVectorUp()
  if not (position and velocity and front and up) then return nil end
  local model=vehicle:getJBeamFilename()
  if not safeName(model) then return nil end
  local config=nil
  local object=scenetree.findObjectById(vehicle:getID())
  local colors=nil
  if object then
    local path=object:getField('partConfig','0')
    if type(path)=='string' and #path<160 and path:match('^vehicles/[%w_%-]+/[%w_%-]+%.pc$') then
      config=path
    end
    local function rgba(color)
      if not color then return nil end
      local values={color.x,color.y,color.z,color.w}
      for i=1,4 do if not finite(values[i]) or values[i]<0 or values[i]>4 then return nil end end
      return values
    end
    local primary=rgba(object.color)
    if primary then colors={primary,rgba(object.colorPalette0),rgba(object.colorPalette1)} end
  end
  local acceleration={0,0,0}
  local yawRate=0
  if previousMotion and previousMotion.id==vehicle:getID() and
    previousMotion.generation==ownGeneration then
    local dt=clock-previousMotion.time
    if dt>=0.02 and dt<=0.5 then
      acceleration={
        clamp((velocity.x-previousMotion.velocity[1])/dt,-40,40),
        clamp((velocity.y-previousMotion.velocity[2])/dt,-40,40),
        clamp((velocity.z-previousMotion.velocity[3])/dt,-40,40)}
      local old=previousMotion.front
      yawRate=clamp(math.atan2(old[1]*front.y-old[2]*front.x,
        old[1]*front.x+old[2]*front.y)/dt,-4,4)
    end
  end
  previousMotion={id=vehicle:getID(),generation=ownGeneration,time=clock,
    velocity={velocity.x,velocity.y,velocity.z},front={front.x,front.y}}
  return {
    vehicle=model,config=config,token=tostring(ownGeneration),
    colors=colors,
    position={position.x,position.y,position.z},velocity={velocity.x,velocity.y,velocity.z},
    acceleration=acceleration,yawRate=yawRate,
    front={front.x,front.y,front.z},up={up.x,up.y,up.z},
    input={ownInput[1],ownInput[2],ownInput[3],ownInput[4],ownInput[5]},
    parked=ownInput[4]>0.5 and
      (velocity.x^2+velocity.y^2+velocity.z^2)<0.25,
    electrics={ownElectrics[1],ownElectrics[2],ownElectrics[3],ownElectrics[4],ownElectrics[5],ownElectrics[6]},
    damage=ownInput[6],broken=ownBroken,nodes=ownNodes,deformed=ownDeformed,
    convoyLeader=convoyLeaderId,ping=ownPing
  }
end

function M.onVehicleResetted(id)
  if id==ownId then
    ownGeneration=ownGeneration+1; previousMotion=nil
    ownBroken={}; ownNodes={}; ownDeformed={}
  end
end

function M.onPreRender()
  if not showNames then return end
  local mine=be and be:getPlayerVehicle(0)
  if mine then nameplates.draw(remote.nameplates(mine),nameplateDistance) end
end

function M.onUpdate(dt)
  dt=clamp(tonumber(dt) or 0,0,0.1)
  clock=clock+dt
  if ghostMode then
    ghostRefresh=ghostRefresh+dt
    if ghostRefresh>=1 then ghostRefresh=0; applyCollisionMode() end
  end
  local network=net()
  if not network then return end
  local state=network.status(false)
  local motionTime=network.nowSeconds and network.nowSeconds() or clock
  diagnostics.write(state,clock,false)
  local checkpoint=network.getCheckpoint and network.getCheckpoint()
  if checkpoint and checkpoint.id~=lastCheckpointId then
    lastCheckpointId=checkpoint.id
    lastCheckpointHitAttempt=-10
  elseif not checkpoint then
    lastCheckpointId=nil
  end
  local checkpointHit=false
  if checkpoint and type(checkpoint.hits)=='table' then
    for _,id in ipairs(checkpoint.hits) do
      if id==state.player_id then checkpointHit=true; break end
    end
  end
  if checkpoint and not checkpointHit and clock-lastCheckpointHitAttempt>=2 and
    type(checkpoint.position)=='table' and
    #checkpoint.position==3 and state.connected then
    local vehicle=be and be:getPlayerVehicle(0)
    local p=vehicle and vehicle:getPosition()
    local q=checkpoint.position
    if p and (p.x-q[1])^2+(p.y-q[2])^2+(p.z-q[3])^2<36 then
      if network.sendCheckpointHit(checkpoint.id) then lastCheckpointHitAttempt=clock end
    end
  end
  if markerActive and not state.marker then
    if core_groundMarkers and core_groundMarkers.setFocus then
      pcall(core_groundMarkers.setFocus,nil)
    end
    markerActive=false
    lastMarkerAt=nil
  end
  if state.marker and state.marker.at~=lastMarkerAt then
    lastMarkerAt=state.marker.at
    local q=state.marker.position
    if map and map.findClosestRoad and core_groundMarkers and core_groundMarkers.setFocus then
      local ok,a=pcall(map.findClosestRoad,vec3(q[1],q[2],q[3]))
      if ok and a then
        markerActive=pcall(core_groundMarkers.setFocus,a,8,100,150,
          vec3(q[1],q[2],q[3]),nil,{0.914,0.263,0.039})
      end
    end
  end
  local tracked=be and be:getPlayerVehicle(0)
  if ghostMode and tracked and tracked:getID()~=ghostOwnId then applyOwnOpacity() end
  if tracked and not remote.isRemoteId(tracked:getID()) and
    not traffic.isTrafficId(tracked:getID()) then
    statistics.update(tracked,dt,state.connected)
  else
    statistics.pause()
  end
  if state.connected then reconnectCount=0 end
  if cfg.autoConnect and (state.state=='error' or state.state=='disconnected') and
    clock>=reconnectAt and (initialConnectPending or
      (cfg.autoReconnect and reconnectCount<reconnectAttempts)) then
    initialConnectPending=false
    reconnectCount=reconnectCount+1
    reconnectAt=clock+reconnectInterval
    M.connect()
    state=network.status(false)
  end
  statusTimer=statusTimer+dt
  if statusTimer>=statusInterval then statusTimer=0; publishStatus() end
  if not state.connected then
    remote.clear()
    traffic.clear()
    return
  end
  traffic.update(network,dt)
  timeSyncTimer=timeSyncTimer+dt
  if state.role=='HOST' and timeSyncTimer>=5 then
    timeSyncTimer=0
    if core_environment and core_environment.getTimeOfDay and network.sendTimeOfDay then
      local tod=core_environment.getTimeOfDay()
      if type(tod)=='table' and type(tod.time)=='number' then network.sendTimeOfDay(tod) end
    end
  elseif state.role~='HOST' and network.takeTimeOfDay then
    local tod=network.takeTimeOfDay()
    if tod and core_environment and core_environment.setTimeOfDay then
      pcall(core_environment.setTimeOfDay,tod)
    end
  end
  if state.role~='HOST' and network.takeGroupTeleport then
    local pose=network.takeGroupTeleport()
    if pose then actions.applyGroup(be:getPlayerVehicle(0),pose,state.role) end
  end
  if cfg.showRemoteVehicles then
    if network.getPeers then remote.reconcile(network.getPeers()) end
    if network.takePeerStates then
      for _,packet in pairs(network.takePeerStates()) do
        remote.accept(packet,tonumber(packet.received_at) and
          packet.received_at/1000 or motionTime)
      end
    else
      local packet=network.getLastPeerState and network.getLastPeerState()
      if packet then remote.accept(packet,motionTime) end
    end
  else
    remote.clear()
    if network.takePeerStates then network.takePeerStates() end
  end
  local mine=be:getPlayerVehicle(0)
  if not mine then return end
  if (remote.isRemoteId and remote.isRemoteId(mine:getID())) or
     traffic.isTrafficId(mine:getID()) then
    local own=ownId and be:getObjectByID(ownId)
    if own then pcall(function() be:enterVehicle(0,own) end) end
    return
  end
  if mine:getID()~=ownId then
    ownId=mine:getID(); ownGeneration=ownGeneration+1; previousMotion=nil
    ownBroken={}; ownNodes={}; ownDeformed={}
  end
  if state.peer_count>0 then
    inputTimer=inputTimer+dt
    if inputTimer>=inputInterval then inputTimer=0; requestInput(mine) end
    damageTimer=damageTimer+dt
    if damageTimer>=0.5 then damageTimer=0; damage.request(mine) end
    sendTimer=sendTimer+dt
    if sendTimer>=sendInterval then
      sendTimer=sendTimer-sendInterval
      local data=ownVehicleState(mine)
      if data then network.sendState(data) end
    end
  end
  if cfg.showRemoteVehicles then
    remote.update(mine,motionTime,interpolation,maxExtrapolation,snapMeters,spawnGap)
  end
end

function M.onExtensionLoaded()
  statistics.load()
  local saved=jsonReadFile(CONFIG_FILE)
  if type(saved)~='table' then saved={} end
  local function fromEnv(name)
    return os and type(os.getenv)=='function' and os.getenv(name) or nil
  end
  local host=fromEnv('LMP_HOST') or saved.host or cfg.host
  displayHost=fromEnv('LMP_DISPLAY_HOST') or saved.displayHost or host
  local port=tonumber(fromEnv('LMP_PORT') or saved.port or cfg.port)
  displayPort=tonumber(fromEnv('LMP_DISPLAY_PORT') or saved.displayPort) or port
  local room=fromEnv('LMP_ROOM') or saved.room or cfg.room
  local nickname=fromEnv('LMP_NICK') or saved.nickname or cfg.nickname
  local playerLimit=tonumber(saved.playerLimit) or cfg.playerLimit
  local password=fromEnv('LMP_PASSWORD') or saved.password or cfg.password
  local autostart=fromEnv('LMP_AUTOCONNECT')
  sendInterval=1/clamp(math.floor(tonumber(saved.networkRate) or 25),10,60)
  interpolation=clamp((tonumber(saved.interpolationMs) or 100)/1000,0.05,0.30)
  maxExtrapolation=clamp((tonumber(saved.maxExtrapolationMs) or 100)/1000,0,0.50)
  snapMeters=clamp(tonumber(saved.snapMeters) or 5,2,20)
  spawnGap=clamp(tonumber(saved.spawnDistanceMeters) or 5,4,12)
  showNames=saved.showPlayerNames~=false
  nameplateDistance=clamp(tonumber(saved.nameplateDistance) or 100,20,500)
  configuredOpacity=clamp(tonumber(saved.remoteOpacityPercent) or 100,20,100)
  remote.setOpacity(configuredOpacity)
  reconnectInterval=clamp(tonumber(saved.reconnectIntervalSeconds) or 5,3,30)
  reconnectAttempts=clamp(tonumber(saved.reconnectAttempts) or 8,1,100)
  uiTheme=saved.uiTheme=='Light' and 'Light' or 'Dark'
  if type(saved.accentHex)=='string' and saved.accentHex:match('^#[0-9A-Fa-f]+$') and
    #saved.accentHex==7 then accentHex=saved.accentHex end
  local network=net()
  if network then
    if network.setConnectionTimeout then
      network.setConnectionTimeout(tonumber(saved.connectionTimeoutMs) or 10000)
    end
    local ok=network.configure(host,port,room,nickname,playerLimit,password)
    if ok then
      cfg={host=host,port=port,room=room,nickname=nickname,playerLimit=playerLimit,password=password,
        autoConnect=autostart~=nil and autostart=='1' or (autostart==nil and saved.autoConnect==true),
        autoReconnect=saved.autoReconnect~=false,
        showRemoteVehicles=saved.showRemoteVehicles~=false}
    end
  end
  reconnectAt=0
  initialConnectPending=cfg.autoConnect
  publishStatus()
  return true
end

function M.onExtensionUnloaded()
  if ghostMode then M.setGhostMode(false) end
  statistics.save()
  remote.clear()
  traffic.clear()
  local network=net()
  if network then network.disconnect() end
end

return M
