"""Loopback smoke test for the simple Desktop/server.py relay."""
import socket
import subprocess
import sys
import time
from pathlib import Path


server = Path.home() / "Desktop" / "server.py"
process = subprocess.Popen([sys.executable, str(server)], stdout=subprocess.DEVNULL)
sockets = [socket.socket(socket.AF_INET, socket.SOCK_DGRAM) for _ in range(3)]
try:
    time.sleep(0.3)
    for sock in sockets:
        sock.bind(("127.0.0.1", 0))
        sock.settimeout(0.5)
    address = ("127.0.0.1", 25565)
    sockets[0].sendto(b"a-join", address)
    time.sleep(0.05)
    sockets[1].sendto(b"b-join", address)
    assert sockets[0].recvfrom(100)[0] == b"b-join"
    sockets[2].sendto(b"c-reject", address)
    sockets[0].sendto(b"a-state", address)
    assert sockets[1].recvfrom(100)[0] == b"a-state"
    sockets[1].sendto(b"b-state", address)
    assert sockets[0].recvfrom(100)[0] == b"b-state"
    try:
        sockets[2].recvfrom(100)
        raise AssertionError("third peer received a forwarded packet")
    except socket.timeout:
        pass
    print("relay smoke test passed: two peers exchange; third is ignored")
finally:
    for sock in sockets:
        sock.close()
    process.terminate()
    process.wait(timeout=3)
