"""Protocol integration test for the LegacyMP relay."""
import json
import socket
import subprocess
import sys
import time
from pathlib import Path


root = Path(__file__).resolve().parents[1]
exe = root / "dist" / "LegacyMP.exe"
address = sys.argv[1] if len(sys.argv) > 1 else "127.0.0.1"
probe = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
probe.bind((address, 0))
port = probe.getsockname()[1]
probe.close()
process = subprocess.Popen([str(exe), "--server", str(port)], creationflags=subprocess.CREATE_NO_WINDOW)
clients = [socket.socket(socket.AF_INET, socket.SOCK_DGRAM) for _ in range(4)]


def send(index, packet):
    clients[index].sendto(json.dumps(packet).encode(), (address, port))


def receive(index):
    return json.loads(clients[index].recvfrom(4096)[0])


try:
    time.sleep(0.2)
    for client in clients:
        client.bind((address, 0))
        client.settimeout(1)
    for index, nick in enumerate(("Alice", "Bob")):
        packet = {"type": "HELLO", "version": 1, "room": "TEST", "nickname": nick}
        if index == 0:
            packet["player_limit"] = 3
        send(index, packet)
        assert receive(index)["type"] == "WELCOME"
    assert receive(0)["type"] == "PEER_JOINED"
    send(2, {"type": "HELLO", "version": 1, "room": "TEST", "nickname": "Third"})
    assert receive(2)["type"] == "WELCOME"
    assert receive(0)["type"] == "PEER_JOINED"
    assert receive(1)["type"] == "PEER_JOINED"
    send(3, {"type": "HELLO", "version": 1, "room": "TEST", "nickname": "Fourth"})
    assert receive(3)["type"] == "ERROR"
    state = {"vehicle": "pickup", "position": [1, 2, 3]}
    send(0, {"type": "STATE", "seq": 1, "state": state})
    packet = receive(1)
    assert packet["type"] == "PEER_STATE" and packet["state"] == state
    packet = receive(2)
    assert packet["type"] == "PEER_STATE" and packet["state"] == state
    send(0, {"type": "STATE", "seq": 1, "state": state})
    clients[1].settimeout(0.2)
    try:
        receive(1)
        raise AssertionError("duplicate state was forwarded")
    except socket.timeout:
        pass
    send(1, {"type": "PING", "seq": 7, "client_time": 123})
    assert receive(1)["type"] == "PONG"
    send(0, {"type": "LEAVE"})
    assert receive(1)["type"] == "PEER_LEFT"
    print("LegacyMP relay: handshake, room broadcast, dedupe, ping, leave OK")
finally:
    for client in clients:
        client.close()
    process.terminate()
    process.wait(timeout=3)
