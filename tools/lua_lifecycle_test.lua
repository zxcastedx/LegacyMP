-- Temporary lifecycle test: validation, duplicate connect, reconnect, disconnect.
package.path = 'lua/ge/extensions/?.lua;' .. package.path
local socket = require('socket')
local BT = require('beamngTogether')

BT.onExtensionLoaded()

print('BAD ROOM: ' .. tostring(BT.configure('127.0.0.1', 27015, 'BAD ROOM', 'X')))
print('BAD PORT: ' .. tostring(BT.configure('127.0.0.1', 99999, 'TEST', 'X')))
print('BAD NICK: ' .. tostring(BT.configure('127.0.0.1', 27015, 'TEST', string.rep('x', 40))))
print('GOOD CONFIG: ' .. tostring(BT.configure('127.0.0.1', 27015, 'TEST', 'LuaLife')))

local function pump(seconds)
  local deadline = socket.gettime() + seconds
  while socket.gettime() < deadline do
    BT.onUpdate(0.016)
    socket.sleep(0.01)
  end
end

print('CONNECT 1: ' .. tostring(BT.connect()))
print('CONNECT 2 (duplicate): ' .. tostring(BT.connect()))
pump(3)
BT.status()
print('SEND STATE: ' .. tostring(BT.sendTestState()))
pump(1)
print('DISCONNECT: ' .. tostring(BT.disconnect()))
print('DISCONNECT 2: ' .. tostring(BT.disconnect()))
local info = BT.status(false)
print('AFTER DISCONNECT: state=' .. tostring(info.state) .. ' sent=' .. tostring(info.packets_sent))

print('CONNECT AGAIN: ' .. tostring(BT.connect()))
pump(3)
info = BT.status(false)
print('AFTER RECONNECT: state=' .. tostring(info.state) .. ' sent=' .. tostring(info.packets_sent) .. ' recv=' .. tostring(info.packets_received))
BT.status()
BT.disconnect()
BT.onExtensionUnloaded()
print('DONE')
