local M={}
local MAX_BEAMS=64
local MAX_NODES=16
local MAX_DEFORMED=8

local function finite(n)
  return type(n)=='number' and n==n and math.abs(n)<1000
end

function M.request(vehicle)
  vehicle:queueLuaCommand([[if obj and v and v.data and v.data.beams and v.data.nodes then
    local broken,affected,candidates,deformed={}, {}, {}, {}
    for _,beam in pairs(v.data.beams) do
      local id=beam.cid
      local isBroken=obj:beamIsBroken(id)
      if isBroken then broken[#broken+1]=id end
      local deformation=obj:getBeamDeformation(id)
      if type(deformation)=='number' and deformation>0.10 and deformation<100 then
        local length=obj:getBeamRestLength(id)
        if type(length)=='number' and length>0 and length<1000 then
          deformed[#deformed+1]={id,length,deformation}
        end
      end
      if isBroken or (type(deformation)=='number' and deformation>0.10) then
        if beam.id1 then affected[beam.id1]=true end
        if beam.id2 then affected[beam.id2]=true end
      end
    end
    table.sort(broken)
    table.sort(deformed,function(a,b) return a[1]<b[1] end)
    for _,node in pairs(v.data.nodes) do
      if affected[node.cid] and node.pos then
        local p=obj:getNodePosition(node.cid)
        local base=node.pos
        if p then
          local dx,dy,dz=p.x-base.x,p.y-base.y,p.z-base.z
          local displacement=dx*dx+dy*dy+dz*dz
          if displacement>0.0064 and displacement<400 then
            candidates[#candidates+1]={node.cid,p.x,p.y,p.z,displacement}
          end
        end
      end
    end
    table.sort(candidates,function(a,b)
      return a[5]==b[5] and a[1]<b[1] or a[5]>b[5]
    end)
    local function slice(items,limit,cursor)
      local count=#items
      local result={}
      if count==0 then return result,0 end
      local start=cursor%count
      for i=1,math.min(limit,count) do
        result[#result+1]=items[(start+i-1)%count+1]
      end
      return result,(start+#result)%count
    end
    local selectedBroken
    selectedBroken,legacyMPBrokenCursor=slice(broken,64,legacyMPBrokenCursor or 0)
    local selectedNodes
    selectedNodes,legacyMPNodeCursor=slice(candidates,16,legacyMPNodeCursor or 0)
    local selectedDeformed
    selectedDeformed,legacyMPDeformedCursor=slice(deformed,8,legacyMPDeformedCursor or 0)
    local nodes={}
    for _,n in ipairs(selectedNodes) do
      nodes[#nodes+1]=string.format('{%d,%.3f,%.3f,%.3f}',n[1],n[2],n[3],n[4])
    end
    local lengths={}
    for _,b in ipairs(selectedDeformed) do
      lengths[#lengths+1]=string.format('{%d,%.3f,%.3f}',b[1],b[2],b[3])
    end
    obj:queueGameEngineLua('btGameplay.onLocalDamage('..obj:getID()..',{'..
      table.concat(selectedBroken,',')..'},{'..table.concat(nodes,',')..'},{'..
      table.concat(lengths,',')..'})')
  end]])
end

function M.valid(list)
  if type(list)~='table' or #list>MAX_BEAMS then return false end
  for _,id in ipairs(list) do
    if type(id)~='number' or id<0 or id>100000 or id~=math.floor(id) then return false end
  end
  return true
end

function M.validNodes(list)
  if type(list)~='table' or #list>MAX_NODES then return false end
  for _,node in ipairs(list) do
    if type(node)~='table' or #node~=4 or type(node[1])~='number' or
      node[1]<0 or node[1]>100000 or node[1]~=math.floor(node[1]) then return false end
    for i=2,4 do if not finite(node[i]) then return false end end
  end
  return true
end

function M.validDeformed(list)
  if type(list)~='table' or #list>MAX_DEFORMED then return false end
  for _,beam in ipairs(list) do
    if type(beam)~='table' or #beam~=3 or type(beam[1])~='number' or
      beam[1]<0 or beam[1]>100000 or beam[1]~=math.floor(beam[1]) or
      not finite(beam[2]) or beam[2]<=0 or not finite(beam[3]) or
      beam[3]<=0 then return false end
  end
  return true
end

function M.apply(obj,broken,nodes,deformed,context)
  if M.valid(broken) then
    local applied=context.appliedBroken or {}
    local new={}
    for _,id in ipairs(broken) do
      if not applied[id] then
        new[#new+1]=id
        applied[id]=true
      end
    end
    context.appliedBroken=applied
    if #new>0 then
      obj:queueLuaCommand('if obj and v and v.data and v.data.beams then '..
        'if not legacyMPBeamCids then legacyMPBeamCids={} '..
        'for _,beam in pairs(v.data.beams) do legacyMPBeamCids[beam.cid]=true end end '..
        'for _,id in ipairs({'..table.concat(new,',')..'}) do '..
        'if legacyMPBeamCids[id] and not obj:beamIsBroken(id) then obj:breakBeam(id) end end end')
    end
  end
  if M.validDeformed(deformed) then
    local applied=context.appliedDeformed or {}
    local updates={}
    for _,beam in ipairs(deformed) do
      local old=applied[beam[1]]
      if not old or math.abs(old[1]-beam[2])>0.02 or beam[3]>old[2]+0.05 then
        updates[#updates+1]=string.format('{%d,%.3f,%.3f}',beam[1],beam[2],beam[3])
        applied[beam[1]]={beam[2],beam[3]}
      end
    end
    context.appliedDeformed=applied
    if #updates>0 then
      obj:queueLuaCommand('if obj and v and v.data and v.data.beams then '..
        'if not legacyMPBeamCids then legacyMPBeamCids={} '..
        'for _,beam in pairs(v.data.beams) do legacyMPBeamCids[beam.cid]=true end end '..
        'for _,b in ipairs({'..table.concat(updates,',')..'}) do '..
        'if legacyMPBeamCids[b[1]] then '..
        'pcall(obj.setBeamLength,obj,b[1],b[2]) '..
        'if beamstate and beamstate.beamDeformed then '..
        'pcall(beamstate.beamDeformed,b[1],b[3]) end end end end')
    end
  end
  if not M.validNodes(nodes) then return end
  local applied=context.appliedNodes or {}
  local updates={}
  for _,node in ipairs(nodes) do
    local id=node[1]
    local old=applied[id]
    if not old or (node[2]-old[1])^2+(node[3]-old[2])^2+
      (node[4]-old[3])^2>0.0225 then
      updates[#updates+1]=string.format('{%d,%.3f,%.3f,%.3f}',
        id,node[2],node[3],node[4])
      applied[id]={node[2],node[3],node[4]}
    end
  end
  context.appliedNodes=applied
  if #updates==0 then return end
  obj:queueLuaCommand('if obj and v and v.data and v.data.nodes then '..
    'if not legacyMPNodeCids then legacyMPNodeCids={} '..
    'for _,node in pairs(v.data.nodes) do legacyMPNodeCids[node.cid]=true end end '..
    'for _,n in ipairs({'..table.concat(updates,',')..'}) do '..
    'if legacyMPNodeCids[n[1]] then '..
    'pcall(obj.setNodePosition,obj,n[1],vec3(n[2],n[3],n[4]):toFloat3()) '..
    'end end end')
end

return M
