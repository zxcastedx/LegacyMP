-- LegacyMP world labels for BeamNG.drive 0.14.
local M={}

function M.draw(labels,maxDistance)
  if not debugDrawer or not debugDrawer.drawTextAdvanced then return end
  for _,label in ipairs(labels or {}) do
    if label.distance and label.distance<=maxDistance and
      type(label.nickname)=='string' and #label.nickname<=24 and label.position then
      local p=label.position
      pcall(function()
        debugDrawer:drawTextAdvanced(
          Point3F(p.x,p.y,p.z+2.2),String(label.nickname),
          ColorF(1,1,1,1),true,false,ColorI(15,15,15,220))
      end)
    end
  end
end
return M
