"""Run the packaged relay against the game's own Lua runtime."""
import subprocess
import time
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
game = Path(r"C:\Program1\BeamNG.drive")
script = game / "lua" / "console" / "bt_exe_smoke.lua"
network_source = (root / "lua" / "ge" / "extensions" / "btNetwork.lua").read_text(encoding="utf-8")
assert "]=]" not in network_source
script.write_text("package.preload['btNetwork']=function() return assert(loadstring([=[" + network_source + "]=]))() end\n" + """
local socket = require('socket')
local BT = require('btNetwork')
BT.onExtensionLoaded()
assert(BT.configure('127.0.0.1', 27019, 'TOGETHER', 'LuaSmoke'))
assert(BT.connect())
local deadline = socket.gettime() + 2
while socket.gettime() < deadline do
  BT.onUpdate(0.016)
  socket.sleep(0.01)
end
local result = BT.status(false)
print('LMP_EXE_CONNECTED')
assert(result.connected and result.rtt_ms ~= nil)
BT.disconnect()
BT.onExtensionUnloaded()
""", encoding="utf-8")
relay = subprocess.Popen([str(root / "dist" / "LegacyMP.exe"), "--server", "27019"],
                         creationflags=subprocess.CREATE_NO_WINDOW)
try:
    time.sleep(0.2)
    result = subprocess.run([str(game / "Bin64" / "console.x64.exe"),
                             "file", "lua/console/bt_exe_smoke.lua"],
                            cwd=game, capture_output=True, text=True, timeout=15)
    if result.returncode != 0 or not re.search(r"(?m)^LMP_EXE_CONNECTED\s*$", result.stdout):
        print(result.stdout[-1500:])
        raise AssertionError(result.stderr or "Lua client failed to connect to EXE")
    print("LMP_EXE_CONNECTED")
finally:
    relay.terminate()
    relay.wait(timeout=3)
    script.unlink(missing_ok=True)
