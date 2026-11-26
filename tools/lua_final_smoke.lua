-- Final smoke test after the status formatting fix.
package.path = 'lua/ge/extensions/?.lua;' .. package.path
local socket = require('socket')
local BT = require('beamngTogether')

BT.onExtensionLoaded()
print('--- STATUS BEFORE CONNECT ---')
BT.status()

print('CONFIG: ' .. tostring(BT.configure('127.0.0.1', 27015, 'TEST', 'LuaFinal')))
print('CONNECT: ' .. tostring(BT.connect()))

local deadline = socket.gettime() + 3
while socket.gettime() < deadline do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end
print('--- STATUS CONNECTED ---')
BT.status()

print('STATE: ' .. tostring(BT.sendTestState()))
deadline = socket.gettime() + 1
while socket.gettime() < deadline do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end

BT.disconnect()
BT.onExtensionUnloaded()
print('DONE')
