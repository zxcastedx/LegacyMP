-- Verify the 4096-byte send guard and the final build.
package.path = 'lua/ge/extensions/?.lua;' .. package.path
local socket = require('socket')
local BT = require('beamngTogether')

BT.onExtensionLoaded()
print('CONFIG: ' .. tostring(BT.configure('127.0.0.1', 27015, 'TEST', 'LuaBig')))
print('CONNECT: ' .. tostring(BT.connect()))

local deadline = socket.gettime() + 3
while socket.gettime() < deadline do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end

local ok, err = BT.sendState({
  vehicle = 'big',
  position = { 1, 2, 3 },
  rotation = { 0, 0, 0, 1 },
  velocity = { 0, 0, 0 },
  padding = string.rep('x', 5000),
})
print('BIG STATE: ok=' .. tostring(ok) .. ' err=' .. tostring(err))

local info = BT.status(false)
print('AFTER: state=' .. tostring(info.state) ..
  ' send_errors=' .. tostring(info.send_errors) ..
  ' last_error=' .. tostring(info.last_error))
BT.disconnect()
BT.onExtensionUnloaded()
print('DONE')
