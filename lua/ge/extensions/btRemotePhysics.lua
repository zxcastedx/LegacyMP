-- LegacyMP remote physics correction for BeamNG.drive 0.14.
local M={}
local function finite(n) return type(n)=='number' and n==n and math.abs(n)<1000000 end
local function clamp(n,a,b) return math.max(a,math.min(b,n)) end

function M.install(obj)
  -- Same per-node impulse API used by BeamNG 0.14's vehicle Lua.
  obj:queueLuaCommand([[if not legacyMPImpulse and obj and v and v.data and v.data.nodes then
    local nodes={}
    for _,node in pairs(v.data.nodes) do
      nodes[#nodes+1]={node.cid,obj:getNodeMass(node.cid)}
    end
    legacyMPImpulse=function(x,y,z)
      local dt=obj:getPhysicsDt()
      if not dt or dt<=0 then return end
      for i=1,#nodes do
        local node=nodes[i]
        local k=node[2]/dt
        obj:applyForceVector(node[1],vec3(x*k,y*k,z*k):toFloat3())
      end
    end
  end]])
end

function M.initialVelocity(obj,velocity)
  if not velocity or not finite(velocity[1]) or not finite(velocity[2]) or
    not finite(velocity[3]) then return end
  obj:queueLuaCommand(string.format([[if legacyMPImpulse then
    local current=obj:getVelocity()
    legacyMPImpulse(%.4f-current.x,%.4f-current.y,%.4f-current.z)
  end]],clamp(velocity[1],-100,100),clamp(velocity[2],-100,100),
    clamp(velocity[3],-100,100)))
end

function M.correct(obj,target,actual,clock,context,snapMeters,allowSnap)
  local dx,dy,dz=target.p[1]-actual.x,target.p[2]-actual.y,target.p[3]-actual.z
  local error=math.sqrt(dx*dx+dy*dy+dz*dz)
  -- Ordinary physics drift is corrected through velocity. A large position
  -- jump usually means the owner reset or teleported the vehicle.
  if allowSnap and error>math.max(40,snapMeters*5) and
    clock-(context.lastSnap or -10)>3 then
    local q=quatFromDir(vec3(-target.d[1],-target.d[2],-target.d[3]),
      vec3(target.u[1],target.u[2],target.u[3]))
    obj:setPositionRotation(target.p[1],target.p[2],target.p[3],q.x,q.y,q.z,q.w)
    context.lastSnap=clock
    return 'snap'
  end
  if allowSnap and error<2 and
    target.v[1]^2+target.v[2]^2+target.v[3]^2<1 and
    clock-(context.lastRotation or -10)>2 and obj.getDirectionVector then
    local direction=obj:getDirectionVector()
    if direction then
      local dot=direction.x*target.d[1]+direction.y*target.d[2]+direction.z*target.d[3]
      if dot<0 then
        local q=quatFromDir(vec3(-target.d[1],-target.d[2],-target.d[3]),
          vec3(target.u[1],target.u[2],target.u[3]))
        obj:setPositionRotation(actual.x,actual.y,actual.z,q.x,q.y,q.z,q.w)
        context.lastRotation=clock
        return 'rotate'
      end
    end
  end
  if clock-(context.lastCorrection or -10)<0.08 then return 'idle' end
  local velocity=obj:getVelocity()
  if not velocity then return 'idle' end
  local vx=target.v[1]+dx*1.5-velocity.x
  local vy=target.v[2]+dy*1.5-velocity.y
  local vz=target.v[3]+dz*1.5-velocity.z
  if error<0.15 and vx*vx+vy*vy+vz*vz<0.25 then return 'idle' end
  local dt=clamp(clock-(context.lastCorrection or clock-0.08),0.02,0.12)
  local gain=clamp(dt*5,0.1,0.6)
  local ix,iy,iz=vx*gain,vy*gain,vz*gain
  -- Limit the total velocity change so diagonal corrections are no stronger.
  local limit=allowSnap and clamp(error*0.2+0.5,0.7,2.5) or 0.08
  local amount=math.sqrt(ix*ix+iy*iy+iz*iz)
  if amount>limit then
    local scale=limit/amount
    ix,iy,iz=ix*scale,iy*scale,iz*scale
  end
  if finite(ix) and finite(iy) and finite(iz) then
    obj:queueLuaCommand(string.format('if legacyMPImpulse then legacyMPImpulse(%.4f,%.4f,%.4f) end',ix,iy,iz))
    context.lastCorrection=clock
  end
  return 'soft'
end

return M
