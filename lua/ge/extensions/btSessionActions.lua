-- LegacyMP group actions, kept separate from the gameplay update loop.
local M={}
local function finite(n) return type(n)=='number' and n==n and math.abs(n)<1000000 end

function M.validatePose(pose)
  if type(pose)~='table' or type(pose.position)~='table' or
    type(pose.front)~='table' or type(pose.up)~='table' then return false end
  for _,part in ipairs({pose.position,pose.front,pose.up}) do
    if #part~=3 then return false end
    for i=1,3 do if not finite(part[i]) then return false end end
  end
  return true
end

function M.pose(vehicle)
  if not vehicle then return nil end
  local p,d,u=vehicle:getPosition(),vehicle:getDirectionVector(),vehicle:getDirectionVectorUp()
  if not (p and d and u) then return nil end
  return {position={p.x,p.y,p.z},front={d.x,d.y,d.z},up={u.x,u.y,u.z}}
end

function M.applyGroup(vehicle,pose,role)
  if not vehicle or not M.validatePose(pose) then return false end
  local slot=tonumber(tostring(role or ''):match('PLAYER (%d+)')) or 2
  local angle=((slot-2)%9)*2*math.pi/9
  local p,d,u=pose.position,pose.front,pose.up
  local x,y=p[1]+math.cos(angle)*12,p[2]+math.sin(angle)*12
  if role=='HOST' then x,y=p[1],p[2] end
  local ok=pcall(function()
    local q=quatFromDir(vec3(-d[1],-d[2],-d[3]),vec3(u[1],u[2],u[3]))
    vehicle:setPositionRotation(x,y,p[3]+0.4,q.x,q.y,q.z,q.w)
  end)
  return ok
end
return M
