"""Check room isolation, capacity and role succession on both relays."""
import json
import socket
import subprocess
import sys
import time
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]


def exercise(command):
    probe = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    probe.bind(("127.0.0.1", 0))
    port = probe.getsockname()[1]
    probe.close()
    process = subprocess.Popen(command + [str(port)], creationflags=subprocess.CREATE_NO_WINDOW)
    clients = [socket.socket(socket.AF_INET, socket.SOCK_DGRAM) for _ in range(4)]
    try:
        time.sleep(0.2)
        for client in clients:
            client.bind(("127.0.0.1", 0))
            client.settimeout(1)

        def send(index, packet):
            clients[index].sendto(json.dumps(packet).encode(), ("127.0.0.1", port))

        def receive(index):
            return json.loads(clients[index].recvfrom(4096)[0])

        send(3, {"type": "HELLO", "version": 1, "room": "MISSING", "nickname": "4",
                 "password": "", "player_limit": 3, "create": False})
        missing = receive(3)
        assert missing["type"] == "ERROR" and "not found" in missing["message"].lower()

        for index in range(3):
            send(index, {"type": "HELLO", "version": 1, "room": "A", "nickname": str(index),
                         "password": "secret", "player_limit": 3})
            welcome = receive(index)
            assert welcome["type"] == "WELCOME"
            assert welcome["role"] == ("HOST" if index == 0 else f"PLAYER {index + 1}")
            for earlier in range(index):
                assert receive(earlier)["type"] == "PEER_JOINED"

        pose = {"position": [12, 14, 3], "front": [0, -1, 0], "up": [0, 0, 1]}
        send(0, {"type": "SPAWN_POINT", "pose": pose})
        for index in (1, 2):
            assert receive(index)["pose"] == pose

        send(3, {"type": "HELLO", "version": 1, "room": "A", "nickname": "4", "password": "wrong"})
        assert receive(3)["type"] == "ERROR"
        send(3, {"type": "HELLO", "version": 1, "room": "A", "nickname": "4", "password": "secret"})
        assert receive(3)["type"] == "ERROR"
        traffic = {"type": "TRAFFIC_STATE", "traffic_id": "7", "seq": 1,
                   "state": {"vehicle": "pickup", "position": [10, 20, 30]}}
        send(0, traffic)
        for index in (1, 2):
            packet = receive(index)
            assert packet["type"] == "TRAFFIC_STATE" and packet["traffic_id"] == "7"
        send(0, {"type": "TRAFFIC_CLEAR"})
        for index in (1, 2):
            assert receive(index)["type"] == "TRAFFIC_CLEAR"
        send(1, traffic)
        assert receive(1)["type"] == "ERROR"
        send(1, {"type": "QUICK", "code": 5})
        assert receive(0)["type"] == "QUICK"
        assert receive(2)["type"] == "QUICK"
        send(1, {"type": "MARKER", "position": [1, 2, 3], "label": "Waypoint"})
        assert receive(0)["type"] == "MARKER"
        assert receive(2)["type"] == "MARKER"
        send(0, {"type": "TIME_OF_DAY", "value": {"time": 0.5, "play": False}})
        assert receive(1)["type"] == "TIME_OF_DAY"
        assert receive(2)["type"] == "TIME_OF_DAY"
        send(0, {"type": "GROUP_TELEPORT", "pose": {
            "position": [1, 2, 3], "front": [0, -1, 0], "up": [0, 0, 1]}})
        assert receive(1)["type"] == "GROUP_TELEPORT"
        assert receive(2)["type"] == "GROUP_TELEPORT"
        send(0, {"type": "CHECKPOINT", "position": [5, 6, 7]})
        checkpoint = receive(0)["checkpoint"]
        assert checkpoint["stage"] == 1
        assert receive(1)["type"] == "CHECKPOINT"
        assert receive(2)["type"] == "CHECKPOINT"
        send(1, {"type": "CHECKPOINT_HIT", "id": checkpoint["id"]})
        for index in (0, 1, 2):
            assert receive(index)["type"] == "CHECKPOINT_HIT"
        send(1, {"type": "CHECKPOINT_HIT", "id": checkpoint["id"]})
        assert receive(1)["type"] == "CHECKPOINT_HIT"
        send(0, {"type": "CHECKPOINT", "position": [8, 9, 10]})
        second = receive(0)["checkpoint"]
        assert second["stage"] == 2 and second["hits"] == []
        assert receive(1)["checkpoint"]["stage"] == 2
        assert receive(2)["checkpoint"]["stage"] == 2
        send(1, {"type": "CHECKPOINT_HIT", "id": second["id"]})
        for index in (0, 1, 2):
            assert receive(index)["type"] == "CHECKPOINT_HIT"
        send(0, {"type": "LEAVE"})
        for index in (1, 2):
            assert receive(index)["type"] == "PEER_LEFT"
            changed = receive(index)
            assert changed["type"] == "ROLE_CHANGED" and changed["role"] == "HOST"

        send(3, {"type": "HELLO", "version": 1, "room": "A", "nickname": "4", "password": "secret"})
        welcome = receive(3)
        assert welcome["role"] == "PLAYER 2"
        assert welcome["checkpoint"]["hits"] == [welcome["players"][0]["player_id"]]
        assert welcome["checkpoint"]["stage"] == 2
        assert welcome["spawn_point"] == pose
        for index in (1, 2):
            assert receive(index)["type"] == "PEER_JOINED"
    finally:
        for client in clients:
            client.close()
        process.terminate()
        process.wait(timeout=3)


exercise([str(ROOT / "dist" / "LegacyMP.exe"), "--server"])
exercise([sys.executable, str(ROOT / "server" / "server.py"), "--host", "127.0.0.1", "--port"])
print("LMP_RELAY_ROLES_OK")
