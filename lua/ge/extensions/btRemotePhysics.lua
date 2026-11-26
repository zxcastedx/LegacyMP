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
  if allowSnap and error>snapMeters and clock-(context.lastSnap or -10)>1.5 then
    local q=quatFromDir(vec3(-target.d[1],-target.d[2],-target.d[3]),
      vec3(target.u[1],target.u[2],target.u[3]))
    obj:setPositionRotation(target.p[1],target.p[2],target.p[3],q.x,q.y,q.z,q.w)
    context.lastSnap=clock
    return 'snap'
  end
  if allowSnap and clock-(context.lastRotation or -10)>0.6 and obj.getDirectionVector then
    local direction=obj:getDirectionVector()
    if direction then
      local dot=direction.x*target.d[1]+direction.y*target.d[2]+direction.z*target.d[3]
      if dot<0.82 then
        local q=quatFromDir(vec3(-target.d[1],-target.d[2],-target.d[3]),
          vec3(target.u[1],target.u[2],target.u[3]))
        obj:setPositionRotation(actual.x,actual.y,actual.z,q.x,q.y,q.z,q.w)
        context.lastRotation=clock
        return 'rotate'
      end
    end
  end
  if error<0.25 or clock-(context.lastCorrection or -10)<0.08 then return 'idle' end
  local velocity=obj:getVelocity()
  if not velocity then return 'idle' end
  local vx=target.v[1]-velocity.x
  local vy=target.v[2]-velocity.y
  local vz=target.v[3]-velocity.z
  -- Do not push the local car away through a remote correction impulse.
  local limit=allowSnap and 1.5 or 0.08
  local ix=clamp(dx*1.8+vx*0.35,-limit,limit)
  local iy=clamp(dy*1.8+vy*0.35,-limit,limit)
  local iz=clamp(dz*1.8+vz*0.35,-limit,limit)
  if finite(ix) and finite(iy) and finite(iz) then
    obj:queueLuaCommand(string.format('if legacyMPImpulse then legacyMPImpulse(%.4f,%.4f,%.4f) end',ix,iy,iz))
    context.lastCorrection=clock
  end
  return 'soft'
end

return M
