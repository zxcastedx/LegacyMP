-- Temporary peer-event test for beamngTogether.lua (run first, then lua_peer_test.py).
package.path = 'lua/ge/extensions/?.lua;' .. package.path
local socket = require('socket')
local BT = require('beamngTogether')

BT.onExtensionLoaded()
local ok, err = BT.configure('127.0.0.1', 27015, 'TEST', 'LuaClient')
print('CONFIGURE: ' .. tostring(ok) .. ' ' .. tostring(err))
print('CONNECT: ' .. tostring(BT.connect()))

local started = socket.gettime()
local sent_state = false
while socket.gettime() - started < 9 do
  BT.onUpdate(0.016)
  if not sent_state and socket.gettime() - started > 4 then
    print('SEND TEST STATE: ' .. tostring(BT.sendTestState()))
    sent_state = true
  end
  socket.sleep(0.01)
end
BT.status()
BT.disconnect()
BT.onExtensionUnloaded()
print('DONE')
