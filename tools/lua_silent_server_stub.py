#!/usr/bin/env python3
"""Temporary stub: accepts HELLO, sends WELCOME once, then stays silent.

Used to verify the Lua client's 10-second server-timeout path.
"""
import json
import socket
import time

sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
sock.bind(("127.0.0.1", 27018))
sock.settimeout(0.2)
started = time.monotonic()
welcomed = False
print("stub listening on 127.0.0.1:27018", flush=True)

while time.monotonic() - started < 20:
    try:
        data, addr = sock.recvfrom(4096)
    except socket.timeout:
        continue
    try:
        packet = json.loads(data.decode("utf-8"))
    except Exception as exc:
        print("bad packet:", exc, flush=True)
        continue
    print("<<", json.dumps(packet, ensure_ascii=False), flush=True)
    if packet.get("type") == "HELLO" and not welcomed:
        reply = {
            "type": "WELCOME",
            "version": 1,
            "player_id": "stub0001",
            "room": packet.get("room", "TEST"),
            "players": [],
            "server_time": int((time.monotonic() - started) * 1000),
        }
        sock.sendto(json.dumps(reply, separators=(",", ":")).encode("utf-8"), addr)
        welcomed = True
        print(">> WELCOME (then silence)", flush=True)

sock.close()
print("stub done", flush=True)
