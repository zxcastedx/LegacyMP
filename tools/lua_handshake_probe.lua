-- Temporary protocol probe for the BeamNG 0.14.0.5 console Lua environment.
-- Not part of the extension; used only to verify LuaSocket + JSON against server.py.
local socket = require('socket')
local sock = assert(socket.udp())
sock:settimeout(0)
assert(sock:setpeername('127.0.0.1', 27015))

local function send(pkt)
  local s = jsonEncode(pkt)
  local n, err = sock:send(s)
  print('>> ' .. s .. '  (' .. tostring(n) .. ' bytes, err=' .. tostring(err) .. ')')
end

send({ type = 'HELLO', version = 1, room = 'TEST', nickname = 'LuaProbe' })
local started = socket.gettime()
local gotWelcome, gotPong = false, false
while socket.gettime() - started < 5 do
  local data, err = sock:receive()
  if data then
    print('<< ' .. data)
    local pkt = jsonDecode(data)
    if type(pkt) == 'table' then
      if pkt.type == 'WELCOME' then
        gotWelcome = true
        send({ type = 'PING', seq = 1, client_time = math.floor(socket.gettime() * 1000) })
      elseif pkt.type == 'PONG' then
        gotPong = true
        break
      end
    end
  elseif err ~= 'timeout' then
    print('receive error: ' .. tostring(err))
    break
  end
  socket.sleep(0.01)
end
print('RESULT welcome=' .. tostring(gotWelcome) .. ' pong=' .. tostring(gotPong))
send({ type = 'LEAVE' })
sock:close()
