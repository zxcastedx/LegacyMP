-- LegacyMP bounded broken-beam replication for matching vehicle configs.
local M={}

function M.request(vehicle)
  vehicle:queueLuaCommand([[if v and v.data and v.data.beams then
    local broken={}
    for _,beam in pairs(v.data.beams) do
      if obj:beamIsBroken(beam.cid) then
        broken[#broken+1]=beam.cid
        if #broken>=48 then break end
      end
    end
    table.sort(broken)
    obj:queueGameEngineLua('btGameplay.onLocalDamage({'..table.concat(broken,',')..'})')
  end]])
end

function M.valid(list)
  if type(list)~='table' or #list>48 then return false end
  for _,id in ipairs(list) do
    if type(id)~='number' or id<0 or id>100000 or id~=math.floor(id) then return false end
  end
  return true
end

function M.apply(obj,list,context)
  if not M.valid(list) then return end
  local applied=context.appliedBroken or {}
  local new={}
  for _,id in ipairs(list) do
    if not applied[id] then
      new[#new+1]=id
      applied[id]=true
    end
  end
  if #new==0 then return end
  context.appliedBroken=applied
  obj:queueLuaCommand('if obj and v and v.data and v.data.beams then '..
    'if not legacyMPBeamCids then legacyMPBeamCids={} '..
    'for _,beam in pairs(v.data.beams) do legacyMPBeamCids[beam.cid]=true end end '..
    'for _,id in ipairs({'..table.concat(new,',')..'}) do '..
    'if legacyMPBeamCids[id] and not obj:beamIsBroken(id) then obj:breakBeam(id) end end end')
end

return M
