-- LegacyMP playtime and odometer, stored outside the connection settings.
local M={}
local FILE='settings/legacyMP-stats.json'
local sessionSeconds,totalSeconds,sessionMeters,totalMeters=0,0,0,0
local localSeconds,multiplayerSeconds,localMeters,multiplayerMeters=0,0,0,0
local lastPosition=nil
local saveTimer=0
local function finite(n) return type(n)=='number' and n==n and n>=0 and n<1e12 end

function M.load()
  local saved=jsonReadFile(FILE)
  if type(saved)~='table' then saved={} end
  totalSeconds=finite(saved.totalSeconds) and saved.totalSeconds or 0
  totalMeters=finite(saved.totalMeters) and saved.totalMeters or 0
  localSeconds=finite(saved.localSeconds) and saved.localSeconds or totalSeconds
  multiplayerSeconds=finite(saved.multiplayerSeconds) and saved.multiplayerSeconds or 0
  localMeters=finite(saved.localMeters) and saved.localMeters or totalMeters
  multiplayerMeters=finite(saved.multiplayerMeters) and saved.multiplayerMeters or 0
  sessionSeconds,sessionMeters,lastPosition,saveTimer=0,0,nil,0
end

function M.save()
  pcall(jsonWriteFile,FILE,{totalSeconds=math.floor(totalSeconds),
    totalMeters=math.floor(totalMeters),localSeconds=math.floor(localSeconds),
    multiplayerSeconds=math.floor(multiplayerSeconds),localMeters=math.floor(localMeters),
    multiplayerMeters=math.floor(multiplayerMeters)},true)
end

function M.update(vehicle,dt,multiplayer)
  dt=math.max(0,math.min(tonumber(dt) or 0,0.1))
  sessionSeconds=sessionSeconds+dt
  totalSeconds=totalSeconds+dt
  if multiplayer then multiplayerSeconds=multiplayerSeconds+dt
  else localSeconds=localSeconds+dt end
  local p=vehicle and vehicle:getPosition()
  local v=vehicle and vehicle:getVelocity()
  if p and lastPosition then
    local dx,dy,dz=p.x-lastPosition.x,p.y-lastPosition.y,p.z-lastPosition.z
    local moved=math.sqrt(dx*dx+dy*dy+dz*dz)
    local speed=v and math.sqrt(v.x*v.x+v.y*v.y+v.z*v.z) or 0
    if moved<math.max(5,speed*dt*3) then
      sessionMeters=sessionMeters+moved
      totalMeters=totalMeters+moved
      if multiplayer then multiplayerMeters=multiplayerMeters+moved
      else localMeters=localMeters+moved end
    end
  end
  lastPosition=p and {x=p.x,y=p.y,z=p.z} or nil
  saveTimer=saveTimer+dt
  if saveTimer>=30 then saveTimer=0; M.save() end
end

function M.pause() lastPosition=nil end
function M.status()
  return {sessionSeconds=math.floor(sessionSeconds),totalSeconds=math.floor(totalSeconds),
    sessionMeters=math.floor(sessionMeters),totalMeters=math.floor(totalMeters),
    localSeconds=math.floor(localSeconds),multiplayerSeconds=math.floor(multiplayerSeconds),
    localMeters=math.floor(localMeters),multiplayerMeters=math.floor(multiplayerMeters)}
end
return M
