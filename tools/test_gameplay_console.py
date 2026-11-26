"""Run LegacyMP gameplay against two simulated peers in BeamNG's Lua runtime."""
import os
import re
import subprocess
from pathlib import Path

root = Path(__file__).resolve().parents[1]
game = Path(r"C:\Program1\BeamNG.drive")
script = game / "lua" / "console" / "lmp_gameplay_smoke.lua"
modules = root / "lua" / "ge" / "extensions"


def preload(name):
    source = (modules / (name + ".lua")).read_text(encoding="utf-8")
    assert "]=]" not in source
    return "package.preload['%s']=function() return assert(loadstring([=[%s]=]))() end\n" % (name, source)


script.write_text(preload("btRemotePhysics") + preload("btDamage") + preload("btRemoteVehicles") + preload("btTraffic") + preload("btStatistics") + preload("btSessionActions") + preload("btNameplates") + preload("btSessionStore") + preload("btDiagnostics") + preload("btGameplay") + r"""
guihooks={trigger=function() end}
local savedFiles={}
jsonReadFile=function(path) return savedFiles[path] or {host='127.0.0.1',port=27015,room='TEST',
  nickname='Second',playerLimit=3,autoConnect=false} end
jsonWriteFile=function(path,value) savedFiles[path]=value; return true end
getMissionFilename=function() return 'levels/test/main.level.json' end
log=function() end
Point3F=function(x,y,z) return {x=x,y=y,z=z} end
vec3=Point3F
map={findClosestRoad=function() return 'a','b' end,
  getMap=function() return {nodes={a={pos={x=1,y=-20,z=3}},b={pos={x=1,y=-50,z=3}}}} end}
quatFromDir=function() return {x=0,y=0,z=0,w=1} end
local mine={id=1}
local ownTeleports=0
function mine:getID() return self.id end
function mine:getJBeamFilename() return 'pickup' end
function mine:getPosition() return {x=1,y=2,z=3} end
function mine:getVelocity() return {x=2,y=0,z=0} end
function mine:getDirectionVector() return {x=0,y=-1,z=0} end
function mine:getDirectionVectorUp() return {x=0,y=0,z=1} end
function mine:queueLuaCommand() end
function mine:setPositionRotation() ownTeleports=ownTeleports+1 end
local cars={}
local moved,queued,sent,trafficSent=0,0,0,0
local switchRemote=false
local firstToken=nil
be={}
local collisionsEnabled=true
function be:setDynamicCollisionEnabled(enabled) collisionsEnabled=enabled end
function be:getPlayerVehicle() return switchRemote and cars[1] or mine end
function be:getObjectCount() return #cars+1 end
function be:getObject(i) return i==0 and mine or cars[i] end
function be:getObjectByID(id)
  if id==1 then return mine end
  for _,car in ipairs(cars) do if car.id==id then return car end end
end
function be:enterVehicle() end
core_vehicles={}
function core_vehicles.getModel(model)
  if model=='pickup' or model=='etk800' then return {model={}} end
end
FS={fileExists=function() return true end}
function core_vehicles.spawnNewVehicle(model,options)
  local car={id=#cars+2,model=model,pos=options.pos}
  function car:getID() return self.id end
  function car:getPosition() return self.pos end
  function car:getVelocity() return {x=0,y=0,z=0} end
  function car:getDirectionVector() return {x=0,y=-1,z=0} end
  function car:getDirectionVectorUp() return {x=0,y=0,z=1} end
  function car:getJBeamFilename() return self.model end
  function car:setPositionRotation(x,y,z) self.pos={x=x,y=y,z=z}; moved=moved+1 end
  function car:queueLuaCommand() queued=queued+1 end
  function car:delete() self.deleted=true end
  cars[#cars+1]=car
end
scenetree={findObjectById=function() return nil end}
local packetA={player_id='a',nickname='Alice',seq=1,state={vehicle='pickup',token='1',
  position={1,2,3},velocity={1,0,0},front={0,-1,0},up={0,0,1},
  input={0,0,0.5,0,1},electrics={1,1,0,0,1,0},damage=12}}
local packetB={player_id='b',nickname='Bob',seq=1,state={vehicle='etk800',token='1',
  position={20,20,30},velocity={0,1,0},front={0,-1,0},up={0,0,1},
  input={0,0,0.4,0,1},electrics={2,0,1,0,0,1},damage=0}}
local incoming={a=packetA,b=packetB}
local network={}
function network.status() return {state='connected',connected=true,role='HOST',peer_count=2,peers={'Alice','Bob'}} end
function network.configure(host,port,room,nickname,limit)
  assert(host=='127.0.0.1' and room=='TEST' and nickname=='Second' and limit==3)
  return true
end
function network.getPeers() return {a='Alice',b='Bob'} end
function network.isConnected() return true end
function network.takePeerStates() local current=incoming; incoming={}; return current end
function network.sendState(state)
  assert(state.vehicle=='pickup')
  if firstToken then assert(state.token==firstToken,'token changed on temporary vehicle switch')
  else firstToken=state.token end
  sent=sent+1
  return true
end
function network.sendTrafficState(id,state)
  assert(id=='4' and state.vehicle=='pickup')
  trafficSent=trafficSent+1
  return true
end
function network.disconnect() end
btNetwork=network
local gameplay=require('btGameplay')
assert(gameplay.onExtensionLoaded())
assert(gameplay.setGhostMode(true) and not collisionsEnabled)
assert(gameplay.setGhostMode(false) and collisionsEnabled)
for i=1,200 do
  switchRemote=i==10
  gameplay.onUpdate(0.05)
  if i==15 then assert(gameplay.teleportToPlayer('a')) end
end
assert(ownTeleports==1)
assert(require('btStatistics').status().sessionSeconds>=9)
local labels=0
String=function(s) return s end
ColorF=function() return {} end
ColorI=function() return {} end
debugDrawer={drawTextAdvanced=function() labels=labels+1 end}
gameplay.onPreRender()
assert(labels==2)
assert(require('btSessionActions').applyGroup(mine,
  {position={1,2,3},front={0,-1,0},up={0,0,1}},'abc'))
assert(ownTeleports==2)
assert(gameplay.saveSession())
assert(savedFiles['settings/legacyMP-session.json'].version==2)
assert(type(savedFiles['settings/legacyMP-session.json'].players)=='table')
assert(gameplay.restoreSession())
assert(ownTeleports==3)
assert(#cars==2 and moved<=2 and queued>0 and sent>0,
  string.format('cars=%d moved=%d queued=%d sent=%d',#cars,moved,queued,sent))
local pickup=nil
for _,car in ipairs(cars) do if car.model=='pickup' then pickup=car end end
assert(pickup and (math.abs(pickup.pos.x-1)>4 or math.abs(pickup.pos.y-2)>4),
  'unsafe overlap spawn')
assert(math.abs(pickup.pos.y-2)<0.01,'spawn moved along driving direction')
assert(gameplay.spawnTraffic())
for i=1,20 do gameplay.onUpdate(0.05) end
assert(#cars==3 and trafficSent>0,string.format('cars=%d traffic=%d',#cars,trafficSent))
gameplay.disconnect()
assert(cars[1].deleted and cars[2].deleted)
print('LMP_GAMEPLAY_OK')
""", encoding="utf-8")
try:
    env = dict(os.environ, LMP_HOST="127.0.0.1", LMP_PORT="27015",
               LMP_ROOM="TEST", LMP_NICK="Second", LMP_AUTOCONNECT="0")
    result = subprocess.run([str(game / "Bin64" / "console.x64.exe"),
                             "file", "lua/console/lmp_gameplay_smoke.lua"],
                            cwd=game, env=env, capture_output=True, text=True,
                            encoding="cp1251", errors="replace", timeout=15)
    match = re.search(r"(?m)^LMP_GAMEPLAY_OK\s*$", result.stdout)
    if result.returncode != 0 or not match:
        print(result.stdout[-12000:])
        raise AssertionError(result.stderr or "Lua gameplay smoke failed")
    print(match.group(0))
finally:
    script.unlink(missing_ok=True)
