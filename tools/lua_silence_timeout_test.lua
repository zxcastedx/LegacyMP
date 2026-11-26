-- Temporary test: verify the 10 s server-silence timeout.
package.path = 'lua/ge/extensions/?.lua;' .. package.path
local socket = require('socket')
local BT = require('beamngTogether')

BT.onExtensionLoaded()
print('CONFIG: ' .. tostring(BT.configure('127.0.0.1', 27018, 'TEST', 'LuaDead')))
print('CONNECT: ' .. tostring(BT.connect()))

local started = socket.gettime()
while socket.gettime() - started < 14 do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end

local info = BT.status(false)
print('AFTER SILENCE: state=' .. tostring(info.state) ..
  ' last_error=' .. tostring(info.last_error) ..
  ' pings=' .. tostring(info.pings_sent) ..
  ' pongs=' .. tostring(info.pongs_received) ..
  ' recv=' .. tostring(info.packets_received))
BT.status()
BT.disconnect()
BT.onExtensionUnloaded()
print('DONE')
