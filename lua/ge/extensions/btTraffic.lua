-- LegacyMP host-owned AI traffic for BeamNG.drive 0.14.
local M={}
local cars={}
local pending=nil
local sendTimer=0
local MAX_CARS=6
local opacity=1

local function applyOpacity(obj)
  obj:queueLuaCommand(string.format(
    'if obj and obj.setMeshNameAlpha then obj:setMeshNameAlpha(%.2f,"",true) end',opacity))
end

function M.setOpacity(percent)
  local value=tonumber(percent)
  if not value or value<20 or value>100 then return false end
  opacity=value/100
  for id in pairs(cars) do
    local obj=be and be:getObjectByID(id)
    if obj then applyOpacity(obj) end
  end
  return true
end

local function roadPosition(mine)
  local pos,dir=mine:getPosition(),mine:getDirectionVector()
  if not (pos and dir and map and map.findClosestRoad and map.getMap) then return nil end
  local desired={x=pos.x+dir.x*30,y=pos.y+dir.y*30,z=pos.z}
  local ok,a,b=pcall(map.findClosestRoad,vec3(desired.x,desired.y,desired.z))
  if not ok or not a or not b then return nil end
  local graph=map.getMap()
  local first=graph and graph.nodes and graph.nodes[a]
  local second=graph and graph.nodes and graph.nodes[b]
  if not (first and second and first.pos and second.pos) then return nil end
  local p,q=first.pos,second.pos
  local dx,dy=q.x-p.x,q.y-p.y
  local length=dx*dx+dy*dy
  if length<1 then return nil end
  local t=math.max(0,math.min(1,((desired.x-p.x)*dx+(desired.y-p.y)*dy)/length))
  local x,y,z=p.x+dx*t,p.y+dy*t,p.z+(q.z-p.z)*t
  local offX,offY=x-pos.x,y-pos.y
  if offX*offX+offY*offY<100 then return nil end
  for i=0,(be:getObjectCount() or 0)-1 do
    local vehicle=be:getObject(i)
    local other=vehicle and vehicle:getPosition()
    if other and (x-other.x)^2+(y-other.y)^2<100 then return nil end
  end
  local scale=math.sqrt(length)
  local roadDir={dx/scale,dy/scale,0}
  if roadDir[1]*dir.x+roadDir[2]*dir.y<0 then
    roadDir[1],roadDir[2]=-roadDir[1],-roadDir[2]
  end
  return Point3F(x,y,z+0.5),roadDir
end

local function count()
  local n=0
  for _ in pairs(cars) do n=n+1 end
  return n
end

local function snapshot(car)
  local p,v,d,u=car:getPosition(),car:getVelocity(),
    car:getDirectionVector(),car:getDirectionVectorUp()
  if not (p and v and d and u) then return nil end
  local model=car:getJBeamFilename()
  if type(model)~='string' or not model:match('^[%w_%-]+$') then return nil end
  return {vehicle=model,token=tostring(car:getID()),
    position={p.x,p.y,p.z},velocity={v.x,v.y,v.z},
    front={d.x,d.y,d.z},up={u.x,u.y,u.z},
    input={0,0,0,0,0}}
end

function M.spawn(network)
  local status=network and network.status(false)
  if not status or not status.connected or status.role~='HOST' then return false,'Host only' end
  if pending or count()>=MAX_CARS then return false,'Traffic limit' end
  local mine=be:getPlayerVehicle(0)
  if not mine then return false,'No vehicle' end
  local road,roadDir=roadPosition(mine)
  if not road then return false,'No road' end
  local old={}
  for i=0,(be:getObjectCount() or 0)-1 do
    local obj=be:getObject(i)
    if obj then old[obj:getID()]=true end
  end
  pending={old=old,model='pickup',wait=0,road=road,roadDir=roadDir}
  local ok,err=pcall(function()
    core_vehicles.spawnNewVehicle('pickup',
      {pos=road})
  end)
  pcall(function() be:enterVehicle(0,mine) end)
  if not ok then pending=nil; return false,tostring(err) end
  return true
end

function M.update(network,dt)
  if pending then
    pending.wait=pending.wait+(dt or 0)
    for i=0,(be:getObjectCount() or 0)-1 do
      local obj=be:getObject(i)
      local found=obj and obj:getPosition()
      if obj and not pending.old[obj:getID()] and
        obj.getJBeamFilename and obj:getJBeamFilename()==pending.model and
        found and (found.x-pending.road.x)^2+(found.y-pending.road.y)^2<25 then
        cars[obj:getID()]=true
        if pending.roadDir then
          local p,d=pending.road,pending.roadDir
          pcall(function()
            local q=quatFromDir(vec3(-d[1],-d[2],-d[3]))
            obj:setPositionRotation(p.x,p.y,p.z,q.x,q.y,q.z,q.w)
          end)
        end
        obj:queueLuaCommand("if ai and ai.setMode then ai.setMode('random'); if ai.setAggression then ai.setAggression(0.2) end end")
        applyOpacity(obj)
        pending=nil
        break
      end
    end
    if pending and pending.wait>8 then pending=nil end
  end
  local status=network and network.status(false)
  if not status or not status.connected or status.role~='HOST' then return end
  sendTimer=sendTimer+(dt or 0)
  if sendTimer<0.1 then return end
  sendTimer=sendTimer-0.1
  for id in pairs(cars) do
    local obj=be:getObjectByID(id)
    if obj then
      local state=snapshot(obj)
      if state then network.sendTrafficState(tostring(id),state) end
    else cars[id]=nil end
  end
end

function M.count() return count() end
function M.clear()
  for id in pairs(cars) do
    local obj=be and be:getObjectByID(id)
    if obj then pcall(function() obj:delete() end) end
  end
  cars={}; pending=nil; sendTimer=0
end
function M.isTrafficId(id) return cars[id]==true end
return M
