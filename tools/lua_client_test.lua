-- Temporary end-to-end test of beamngTogether.lua in the BeamNG console Lua runtime.
package.path = 'lua/ge/extensions/?.lua;' .. package.path
local socket = require('socket')
local BT = require('beamngTogether')

BT.onExtensionLoaded()

local ok, err = BT.configure('127.0.0.1', 27015, 'TEST', 'LuaClient')
print('CONFIGURE: ' .. tostring(ok) .. ' ' .. tostring(err))
local cok, cerr = BT.connect()
print('CONNECT: ' .. tostring(cok) .. ' ' .. tostring(cerr))

local deadline = socket.gettime() + 4
while socket.gettime() < deadline do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end
BT.status()

print('SEND TEST STATE: ' .. tostring(BT.sendTestState()))

deadline = socket.gettime() + 2
while socket.gettime() < deadline do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end
BT.status()

BT.disconnect()
BT.status(false)
BT.onExtensionUnloaded()
print('DONE')
