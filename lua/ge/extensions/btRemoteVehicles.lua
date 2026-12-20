-- LegacyMP remote vehicle state. One context per network player.
local M = {}
local physics = require('btRemotePhysics')
local damage = require('btDamage')
local vehicles = {}
local pendingSpawn = nil
local SPAWN_RETRY_SECONDS = 8
local STALE_SECONDS = 8
local opacity=1

function M.setOpacity(percent)
  local number=tonumber(percent)
  if not number or number<20 or number>100 then return false end
  opacity=number/100
  for _,context in pairs(vehicles) do
    local obj=context.remoteId and be and be:getObjectByID(context.remoteId)
    if obj then
      obj:queueLuaCommand(string.format(
        'if obj and obj.setMeshNameAlpha then obj:setMeshNameAlpha(%.2f,"",true) end',opacity))
    end
  end
  return true
end

local function finite(value)
  return type(value)=='number' and value==value and value>-1000000 and value<1000000
end
local function clamp(value,low,high) return math.max(low,math.min(high,value)) end
local function point(value)
  if type(value)~='table' or #value~=3 then return nil end
  for i=1,3 do if not finite(value[i]) then return nil end end
  return {value[1],value[2],value[3]}
end
local function magnitude(value)
  return math.sqrt(value[1]^2+value[2]^2+value[3]^2)
end
local function distance(a,b)
  return magnitude({a[1]-b[1],a[2]-b[2],a[3]-b[3]})
end
local function norm(value)
  local size=magnitude(value)
  if size<0.001 then return nil end
  return {value[1]/size,value[2]/size,value[3]/size}
end
local function mix(a,b,t)
  return {a[1]+(b[1]-a[1])*t,a[2]+(b[2]-a[2])*t,a[3]+(b[3]-a[3])*t}
end
local function hermite(a,b,t,span)
  local t2,t3=t*t,t*t*t
  local h0,h1=2*t3-3*t2+1,t3-2*t2+t
  local h2,h3=-2*t3+3*t2,t3-t2
  return {
    h0*a.p[1]+h1*a.v[1]*span+h2*b.p[1]+h3*b.v[1]*span,
    h0*a.p[2]+h1*a.v[2]*span+h2*b.p[2]+h3*b.v[2]*span,
    h0*a.p[3]+h1*a.v[3]*span+h2*b.p[3]+h3*b.v[3]*span}
end
local function yawVector(v,angle)
  local c,s=math.cos(angle),math.sin(angle)
  return {v[1]*c-v[2]*s,v[1]*s+v[2]*c,v[3]}
end
local function safeName(value)
  return type(value)=='string' and #value>0 and #value<65 and value:match('^[%w_%-]+$')~=nil
end
local function validColors(value)
  if type(value)~='table' or type(value[1])~='table' then return nil end
  local result={}
  for i=1,3 do
    local color=value[i]
    if color then
      if type(color)~='table' or #color~=4 then return nil end
      for j=1,4 do if not finite(color[j]) or color[j]<0 or color[j]>4 then return nil end end
      result[i]=color
    end
  end
  return result
end
local function clearVehicle(context)
  if context.remoteId then
    local obj=be:getObjectByID(context.remoteId)
    if obj then pcall(function() obj:delete() end) end
  end
  context.remoteId=nil
  context.remoteToken=nil
  context.remoteModel=nil
  context.remoteConfig=nil
  context.oldIds=nil
  context.expectedSpawn=nil
  context.spawnOffset=nil
  context.appliedInput=nil
  context.appliedElectrics=nil
  context.appliedBroken=nil
  context.appliedNodes=nil
  context.appliedDeformed=nil
  context.appliedColor=nil
  context.spawnFailures=0
  if pendingSpawn==context.id then pendingSpawn=nil end
end

function M.clear()
  for id,context in pairs(vehicles) do
    clearVehicle(context)
    vehicles[id]=nil
  end
  pendingSpawn=nil
end

function M.reconcile(peers)
  for id,context in pairs(vehicles) do
    if not peers[id] then
      clearVehicle(context)
      vehicles[id]=nil
    else
      context.nickname=peers[id]
    end
  end
end

function M.isRemoteId(vehicleId)
  for _,context in pairs(vehicles) do
    if context.remoteId==vehicleId then return true end
  end
  return false
end

function M.accept(packet,clock)
  if type(packet)~='table' or type(packet.state)~='table' or type(packet.player_id)~='string' then return end
  local state=packet.state
  if not safeName(state.vehicle) or type(state.token)~='string' or #state.token>32 then return end
  local position,velocity,front,up=point(state.position),point(state.velocity),point(state.front),point(state.up)
  if not (position and velocity and front and up and norm(front) and norm(up)) then return end
  local seq=tonumber(packet.seq)
  if not finite(seq) or seq<0 or seq~=math.floor(seq) then return end
  local id=packet.player_id
  local context=vehicles[id]
  if not context then
    context={id=id,nickname=packet.nickname or id,samples={},lastSeq=nil,spawnAt=-10}
    vehicles[id]=context
  end
  if context.lastSeq and seq<=context.lastSeq then return end
  context.lastSeq=seq
  context.nickname=packet.nickname or context.nickname
  local input={0,0,0,0,0}
  if type(state.input)=='table' then
    for i=1,5 do if finite(state.input[i]) then input[i]=clamp(state.input[i],-100,100) end end
  end
  local config=nil
  if type(state.config)=='string' and #state.config<160 and
     state.config:match('^vehicles/[%w_%-]+/[%w_%-]+%.pc$') then config=state.config end
  local sample={time=clock,p=position,v=velocity,d=norm(front),u=norm(up),input=input,
    model=state.vehicle,config=config,token=state.token,damage=finite(state.damage) and state.damage or 0,
    broken=damage.valid(state.broken) and state.broken or nil,
    nodes=damage.validNodes(state.nodes) and state.nodes or nil,
    deformed=damage.validDeformed(state.deformed) and state.deformed or nil,
    ping=finite(state.ping) and clamp(math.floor(state.ping),0,10000) or nil,
    convoyLeader=type(state.convoyLeader)=='string' and
      state.convoyLeader:match('^[a-fA-F0-9]+$') and state.convoyLeader or nil,
    colors=validColors(state.colors),parked=state.parked==true}
  local acceleration=point(state.acceleration)
  sample.a=acceleration and {
    clamp(acceleration[1],-40,40),clamp(acceleration[2],-40,40),
    clamp(acceleration[3],-40,40)} or {0,0,0}
  sample.w=finite(state.yawRate) and clamp(state.yawRate,-4,4) or 0
  if type(state.electrics)=='table' then
    sample.electrics={}
    for i=1,6 do
      if not finite(state.electrics[i]) then sample.electrics=nil; break end
      sample.electrics[i]=clamp(math.floor(state.electrics[i]),0,i==1 and 2 or 1)
    end
  end
  local previous=context.samples[#context.samples]
  if previous and (previous.token~=sample.token or previous.model~=sample.model or
    previous.config~=sample.config) then
    clearVehicle(context)
    context.samples={}
    previous=nil
  end
  if previous then
    local dt=sample.time-previous.time
    if dt>=0.02 and dt<=0.5 then
      if not acceleration then
        sample.a={clamp((sample.v[1]-previous.v[1])/dt,-40,40),
          clamp((sample.v[2]-previous.v[2])/dt,-40,40),
          clamp((sample.v[3]-previous.v[3])/dt,-40,40)}
      end
      if not finite(state.yawRate) then
        sample.w=clamp(math.atan2(previous.d[1]*sample.d[2]-previous.d[2]*sample.d[1],
          previous.d[1]*sample.d[1]+previous.d[2]*sample.d[2])/dt,-4,4)
      end
      sample.a=mix(previous.a,sample.a,0.5)
      sample.w=previous.w*0.5+sample.w*0.5
    end
  end
  context.samples[#context.samples+1]=sample
  while #context.samples>12 do table.remove(context.samples,1) end
end

local function sampleAt(context,time,maxExtrapolation)
  local samples=context.samples
  local count=#samples
  if count==0 then return nil end
  if count==1 or time<=samples[1].time then return samples[1] end
  for i=2,count do
    local b=samples[i]
    if time<=b.time then
      local a=samples[i-1]
      local span=b.time-a.time
      local t=span>0 and clamp((time-a.time)/span,0,1) or 1
      return {p=span>0 and span<=0.3 and hermite(a,b,t,span) or mix(a.p,b.p,t),
        v=mix(a.v,b.v,t),a=mix(a.a,b.a,t),w=a.w+(b.w-a.w)*t,
        d=norm(mix(a.d,b.d,t)) or b.d,
        u=norm(mix(a.u,b.u,t)) or b.u,input=b.input,model=b.model,
        config=b.config,token=b.token,electrics=b.electrics,broken=b.broken,
        nodes=b.nodes,deformed=b.deformed,colors=b.colors,
        convoyLeader=b.convoyLeader,ping=b.ping,parked=b.parked}
    end
  end
  local last=samples[count]
  local ahead=clamp(time-last.time,0,maxExtrapolation)
  local half=0.5*ahead*ahead
  return {p={last.p[1]+last.v[1]*ahead+last.a[1]*half,
    last.p[2]+last.v[2]*ahead+last.a[2]*half,
    last.p[3]+last.v[3]*ahead+last.a[3]*half},
    v={last.v[1]+last.a[1]*ahead,last.v[2]+last.a[2]*ahead,
      last.v[3]+last.a[3]*ahead},a=last.a,w=last.w,
    d=norm(yawVector(last.d,last.w*ahead)) or last.d,
    u=norm(yawVector(last.u,last.w*ahead)) or last.u,
    input=last.input,model=last.model,config=last.config,token=last.token,
    electrics=last.electrics,broken=last.broken,nodes=last.nodes,
    deformed=last.deformed,colors=last.colors,
    convoyLeader=last.convoyLeader,ping=last.ping,parked=last.parked}
end

local function findSpawned(context,target)
  if not context.oldIds then return end
  for i=0,(be:getObjectCount() or 0)-1 do
    local obj=be:getObject(i)
    local pos=obj and obj:getPosition()
    if obj and not context.oldIds[obj:getID()] and obj.getJBeamFilename and
      obj:getJBeamFilename()==target.model and pos and context.expectedSpawn and
      distance({pos.x,pos.y,pos.z},context.expectedSpawn)<5 then
      context.remoteId=obj:getID()
      context.remoteToken=target.token
      context.remoteModel=target.model
      context.remoteConfig=target.config
      context.oldIds=nil
      context.expectedSpawn=nil
      pendingSpawn=nil
      context.lastSnap=-10
      context.lastCorrection=-10
      context.spawnFailures=0
      local pos=obj:getPosition()
      if pos then
        pcall(function()
          local q=quatFromDir(vec3(-target.d[1],-target.d[2],-target.d[3]),
            vec3(target.u[1],target.u[2],target.u[3]))
          obj:setPositionRotation(pos.x,pos.y,pos.z,q.x,q.y,q.z,q.w)
        end)
      end
      pcall(physics.install,obj)
      obj:queueLuaCommand(string.format(
        'if obj and obj.setMeshNameAlpha then obj:setMeshNameAlpha(%.2f,"",true) end',opacity))
      pcall(physics.initialVelocity,obj,target.v)
      return
    end
  end
end

local function spawnPosition(context,target,gap)
  local occupied={}
  for i=0,(be:getObjectCount() or 0)-1 do
    local obj=be:getObject(i)
    if obj and obj.getPosition then
      local p=obj:getPosition()
      if p then occupied[#occupied+1]={p.x,p.y,p.z} end
    end
  end
  local function free(p)
    for _,other in ipairs(occupied) do
      if distance(p,other)<gap then return false end
    end
    return true
  end
  if free(target.p) then return target.p end
  local side=norm({-target.d[2],target.d[1],0}) or {1,0,0}
  local hash=0
  for i=1,#context.id do hash=(hash*33+context.id:byte(i))%65521 end
  for ring=1,5 do
    for step=0,1 do
      local sign=(hash+step)%2==0 and 1 or -1
      local radius=ring*gap
      local p={target.p[1]+side[1]*radius*sign,
        target.p[2]+side[2]*radius*sign,target.p[3]}
      if free(p) then
        context.spawnOffset={p[1]-target.p[1],p[2]-target.p[2],0}
        return p
      end
    end
  end
  return nil
end

local function spawn(context,target,mine,clock,gap)
  local retry=math.min(SPAWN_RETRY_SECONDS*2^(context.spawnFailures or 0),60)
  if pendingSpawn or clock-context.spawnAt<retry then return end
  local modelOk,model=pcall(function() return core_vehicles.getModel(target.model) end)
  if not modelOk or type(model)~='table' or type(model.model)~='table' then
    if not context.missingAsset or context.missingAsset~=target.model then
      log('E','legacyMPRemote','missing vehicle: '..target.model)
      context.missingAsset=target.model
    end
    context.spawnAt=clock
    context.spawnFailures=(context.spawnFailures or 0)+1
    return
  end
  if target.config and FS and FS.fileExists and not FS:fileExists(target.config) then
    if not context.missingAsset or context.missingAsset~=target.config then
      log('E','legacyMPRemote','missing configuration: '..target.config)
      context.missingAsset=target.config
    end
    context.spawnAt=clock
    context.spawnFailures=(context.spawnFailures or 0)+1
    return
  end
  context.missingAsset=nil
  local ids={}
  for i=0,(be:getObjectCount() or 0)-1 do
    local obj=be:getObject(i)
    if obj then ids[obj:getID()]=true end
  end
  local p=spawnPosition(context,target,gap)
  if not p then
    context.spawnAt=clock
    context.spawnFailures=(context.spawnFailures or 0)+1
    return
  end
  local options={pos=Point3F(p[1],p[2],p[3]+0.3)}
  if target.config then options.config=target.config end
  if target.colors then
    options.color=target.colors[1]
    options.color2=target.colors[2]
    options.color3=target.colors[3]
  end
  context.spawnAt=clock
  context.oldIds=ids
  context.expectedSpawn={p[1],p[2],p[3]+0.3}
  pendingSpawn=context.id
  local ok,err=pcall(function() core_vehicles.spawnNewVehicle(target.model,options) end)
  if not ok then
    context.oldIds=nil
    context.expectedSpawn=nil
    pendingSpawn=nil
    context.spawnFailures=(context.spawnFailures or 0)+1
    log('E','legacyMPRemote','spawn: '..tostring(err))
    return
  end
  pcall(function() be:enterVehicle(0,mine) end)
end

local function applyInput(context,obj,input,clock)
  local old=context.appliedInput
  local unchanged=old and old[5]==input[5]
  if unchanged then
    for i=1,4 do if math.abs(old[i]-input[i])>=0.02 then unchanged=false; break end end
  end
  if unchanged and clock-(old.at or 0)<0.25 then return end
  local command=string.format([[if input and input.event then
    input.event('throttle',%.4f,1)
    input.event('brake',%.4f,1)
    input.event('steering',%.4f,1)
    input.event('parkingbrake',%.4f,1)
  end]],clamp(input[1],0,1),clamp(input[2],0,1),clamp(input[3],-1,1),clamp(input[4],0,1))
  if not old or old[5]~=input[5] then
    command=command..string.format("\nif drivetrain and drivetrain.shiftToGear then pcall(drivetrain.shiftToGear,%d) end",
      math.floor(clamp(input[5],-1,10)))
  end
  obj:queueLuaCommand(command)
  context.appliedInput={input[1],input[2],input[3],input[4],input[5],at=clock}
end

local function applyElectrics(context,obj,values,clock)
  if not values then return end
  local old=context.appliedElectrics
  local same=old~=nil
  if same then
    for i=1,6 do if old[i]~=values[i] then same=false; break end end
  end
  if same and clock-(old.at or 0)<0.25 then return end
  local command=string.format([[if electrics and electrics.values then
    local e=electrics.values
    local lights=%d
    local fog=%d==1
    local horn=%d==1
    local hazard=%d==1
    local left=%d==1
    local right=%d==1
    if electrics.setLightsState and e.lights_state~=lights then electrics.setLightsState(lights) end
    if electrics.set_fog_lights and (e.fog==true)~=fog then electrics.set_fog_lights(fog) end
    if electrics.horn and (e.horn==true)~=horn then electrics.horn(horn) end
    if electrics.set_warn_signal and (e.hazard_enabled==true)~=hazard then electrics.set_warn_signal(hazard) end
    if not hazard then
      if electrics.toggle_left_signal and (e.signal_left_input==true)~=left then electrics.toggle_left_signal() end
      if electrics.toggle_right_signal and (e.signal_right_input==true)~=right then electrics.toggle_right_signal() end
    end
  end]],values[1],values[2],values[3],values[4],values[5],values[6])
  obj:queueLuaCommand(command)
  context.appliedElectrics={values[1],values[2],values[3],values[4],values[5],values[6],at=clock}
end

function M.update(mine,clock,interpolation,maxExtrapolation,snapMeters,spawnGap)
  spawnGap=clamp(tonumber(spawnGap) or 5,4,12)
  for id,context in pairs(vehicles) do
    local latest=context.samples[#context.samples]
    if latest and clock-latest.time>STALE_SECONDS then
      -- A temporary packet gap must not trigger another expensive vehicle spawn.
      context.samples={}
    elseif latest then
      local target=sampleAt(context,clock-interpolation,maxExtrapolation)
      if context.remoteId and (context.remoteToken~=target.token or
        context.remoteModel~=target.model or context.remoteConfig~=target.config) then
        clearVehicle(context)
      end
      if pendingSpawn==id then
        findSpawned(context,target)
        if pendingSpawn==id and clock-context.spawnAt>SPAWN_RETRY_SECONDS then
          pendingSpawn=nil
          context.spawnFailures=(context.spawnFailures or 0)+1
        end
      end
      -- A vehicle can appear after the spawn call times out. Keep matching it
      -- until the next retry so a slow load does not create a second copy.
      if not context.remoteId and context.oldIds then findSpawned(context,target) end
      if not context.remoteId then spawn(context,target,mine,clock,spawnGap) end
      if pendingSpawn==id then findSpawned(context,target) end
      local obj=context.remoteId and be:getObjectByID(context.remoteId)
      if context.remoteId and not obj then
        context.remoteId=nil
        context.spawnAt=clock
      end
      if obj then
        if context.spawnOffset then
          local own=mine and mine:getPosition()
          if not own or distance({own.x,own.y,own.z},target.p)>6 then
            local offset=context.spawnOffset
            local length=magnitude(offset)
            local dt=clamp(clock-(context.lastOffsetAt or clock),0,0.1)
            local remaining=math.max(0,length-3*dt)
            if remaining<0.01 then
              context.spawnOffset=nil
            else
              context.spawnOffset={offset[1]*remaining/length,
                offset[2]*remaining/length,offset[3]*remaining/length}
            end
          end
          context.lastOffsetAt=clock
          local offset=context.spawnOffset
          if offset then target.p={target.p[1]+offset[1],target.p[2]+offset[2],target.p[3]+offset[3]} end
        end
        local actual=obj:getPosition()
        local ok,err=pcall(function()
          if actual then
            local own=mine and mine:getPosition()
            local nearOwn=own and
              (distance({own.x,own.y,own.z},target.p)<7 or
               distance({own.x,own.y,own.z},{actual.x,actual.y,actual.z})<7)
            physics.correct(obj,target,actual,clock,context,snapMeters,not nearOwn)
          end
        end)
        if not ok and err~=context.lastTransformError then
          context.lastTransformError=err
          log('E','legacyMPRemote','transform: '..tostring(err))
        end
        if target.parked then target.input[4]=1 end
        applyInput(context,obj,target.input,clock)
        applyElectrics(context,obj,target.electrics,clock)
        damage.apply(obj,target.broken,target.nodes,target.deformed,context)
        if target.colors and core_vehicles.setVehicleColors then
          local serialized=table.concat(target.colors[1],',')
          if serialized~=context.appliedColor then
            pcall(core_vehicles.setVehicleColors,obj:getID(),target.colors)
            context.appliedColor=serialized
          end
        end
      end
    end
  end
end

function M.summary(mine)
  local result={}
  local own=mine and mine:getPosition()
  local ownPoint=own and {own.x,own.y,own.z}
  local front=mine and mine:getDirectionVector()
  for id,context in pairs(vehicles) do
    local latest=context.samples[#context.samples]
    if latest then
      local direction=nil
      if ownPoint and front then
        local dx,dy=latest.p[1]-ownPoint[1],latest.p[2]-ownPoint[2]
        local forward=dx*front.x+dy*front.y
        local side=dx*front.y-dy*front.x
        direction=math.abs(forward)>math.abs(side) and
          (forward>=0 and 'Ahead' or 'Behind') or (side>=0 and 'Left' or 'Right')
      end
      result[#result+1]={id=id,nickname=context.nickname,vehicle=latest.model,
        convoyLeader=latest.convoyLeader,ping=latest.ping,
        speed=math.floor(magnitude(latest.v)*3.6+0.5),
        distance=ownPoint and math.floor(distance(ownPoint,latest.p)+0.5) or nil,
        direction=direction,damage=latest.damage,parked=latest.parked}
    end
  end
  table.sort(result,function(a,b) return a.nickname<b.nickname end)
  return result
end

function M.latest(playerId)
  local context=vehicles[playerId]
  return context and context.samples[#context.samples] or nil
end

function M.assetErrors()
  local result={}
  for id,context in pairs(vehicles) do
    if context.missingAsset then
      result[#result+1]={id=id,nickname=context.nickname,asset=context.missingAsset}
    end
  end
  return result
end

function M.nameplates(mine)
  local labels={}
  local own=mine and mine:getPosition()
  if not own then return labels end
  for id,context in pairs(vehicles) do
    if not id:find('^traffic:') and context.remoteId then
      local obj=be:getObjectByID(context.remoteId)
      local p=obj and obj:getPosition()
      if p then
        labels[#labels+1]={nickname=context.nickname,position=p,
          distance=math.sqrt((p.x-own.x)^2+(p.y-own.y)^2+(p.z-own.z)^2)}
      end
    end
  end
  return labels
end

return M
