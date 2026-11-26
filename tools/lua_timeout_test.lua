-- Temporary timeout test: no server on port 27016.
package.path = 'lua/ge/extensions/?.lua;' .. package.path
local socket = require('socket')
local BT = require('beamngTogether')

BT.onExtensionLoaded()
print('CONFIG: ' .. tostring(BT.configure('127.0.0.1', 27016, 'TEST', 'LuaDown')))
print('CONNECT: ' .. tostring(BT.connect()))

local deadline = socket.gettime() + 8
while socket.gettime() < deadline do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end

local info = BT.status(false)
print('AFTER TIMEOUT: state=' .. tostring(info.state) ..
  ' server_errors=' .. tostring(info.server_errors) ..
  ' receive_errors=' .. tostring(info.receive_errors) ..
  ' last_error=' .. tostring(info.last_error))
BT.status()

print('RECONNECT TO 27015: ' .. tostring(BT.configure('127.0.0.1', 27015, 'TEST', 'LuaDown')))
print('CONNECT: ' .. tostring(BT.connect()))
deadline = socket.gettime() + 3
while socket.gettime() < deadline do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end
info = BT.status(false)
print('RECOVERED: state=' .. tostring(info.state) .. ' player_id=' .. tostring(info.player_id))
BT.disconnect()
BT.onExtensionUnloaded()
print('DONE')
