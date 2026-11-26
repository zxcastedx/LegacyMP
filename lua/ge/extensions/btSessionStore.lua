-- LegacyMP session snapshot for the current map and available peer state.
local M={}
local FILE='settings/legacyMP-session.json'
local function finite(n) return type(n)=='number' and n==n and math.abs(n)<1000000 end

local function coordinates(value)
  if type(value)~='table' or #value~=3 then return false end
  for i=1,3 do if not finite(value[i]) then return false end end
  return true
end

function M.save(vehicle,metadata)
  if not vehicle or not getMissionFilename then return false,'No vehicle' end
  local map=getMissionFilename()
  if type(map)~='string' or map=='' then return false,'No map' end
  local p,d,u=vehicle:getPosition(),vehicle:getDirectionVector(),vehicle:getDirectionVectorUp()
  local model=vehicle:getJBeamFilename()
  if not (p and d and u and type(model)=='string') then return false,'No position' end
  local value={version=2,map=map,model=model,position={p.x,p.y,p.z},
    front={d.x,d.y,d.z},up={u.x,u.y,u.z}}
  if type(metadata)=='table' then
    value.room=metadata.room
    value.host=metadata.host
    value.port=metadata.port
    value.players=metadata.players
    value.timeOfDay=metadata.timeOfDay
  end
  local ok=pcall(jsonWriteFile,FILE,value,true)
  return ok,ok and nil or 'Save failed'
end

function M.restore(vehicle)
  if not vehicle or not getMissionFilename then return false,'No vehicle' end
  local readOk,value=pcall(jsonReadFile,FILE)
  if not readOk then return false,'Invalid saved session' end
  if type(value)~='table' or (value.version~=1 and value.version~=2) then return false,'No saved session' end
  if value.map~=getMissionFilename() then return false,'Different map' end
  if value.model~=vehicle:getJBeamFilename() then return false,'Different vehicle' end
  if not (coordinates(value.position) and coordinates(value.front) and
    coordinates(value.up)) then return false,'Invalid position' end
  local p,d,u=value.position,value.front,value.up
  local ok=pcall(function()
    local q=quatFromDir(vec3(-d[1],-d[2],-d[3]),vec3(u[1],u[2],u[3]))
    vehicle:setPositionRotation(p[1],p[2],p[3]+0.3,q.x,q.y,q.z,q.w)
  end)
  return ok,ok and nil or 'Restore failed',ok and value or nil
end
return M
