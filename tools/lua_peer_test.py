#!/usr/bin/env python3
"""Temporary peer used to exercise the LegacyMP Lua client.

Joins a room, optionally sends a STATE, and leaves. Prints every packet.
Only for local testing; not part of the relay server.
"""
import argparse
import json
import socket
import time


def encode(packet):
    return json.dumps(packet, separators=(",", ":")).encode("utf-8")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=27015)
    ap.add_argument("--room", default="TEST")
    ap.add_argument("--nick", default="PyPeer")
    ap.add_argument("--delay", type=float, default=0.0)
    ap.add_argument("--state-after", type=float, default=1.0)
    ap.add_argument("--leave-after", type=float, default=3.0)
    ap.add_argument("--duration", type=float, default=5.0)
    args = ap.parse_args()

    if args.delay > 0:
        time.sleep(args.delay)

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind(("0.0.0.0", 0))
    sock.settimeout(0.2)
    server = (args.host, args.port)

    def send(packet):
        data = encode(packet)
        sock.sendto(data, server)
        print(">> " + data.decode("utf-8"), flush=True)

    print(f"joining {args.host}:{args.port} room={args.room} nick={args.nick}", flush=True)
    send({"type": "HELLO", "version": 1, "room": args.room, "nickname": args.nick})

    started = time.monotonic()
    welcome_at = None
    state_sent = False
    leave_sent = False
    next_ping = time.monotonic() + 2.0

    while time.monotonic() - started < args.duration:
        now = time.monotonic()
        if welcome_at is not None and not state_sent and now - welcome_at >= args.state_after:
            send({
                "type": "STATE",
                "seq": 1,
                "client_time": int((now - started) * 1000),
                "state": {
                    "vehicle": "peer",
                    "position": [10.0, 20.0, 30.0],
                    "rotation": [0.0, 0.0, 0.0, 1.0],
                    "velocity": [1.0, 2.0, 3.0],
                },
            })
            state_sent = True
        if welcome_at is not None and not leave_sent and now - welcome_at >= args.leave_after:
            send({"type": "LEAVE"})
            leave_sent = True
            break
        if now >= next_ping:
            send({"type": "PING", "seq": 99, "client_time": int((now - started) * 1000)})
            next_ping = now + 2.0

        try:
            data, _ = sock.recvfrom(4096)
        except socket.timeout:
            continue
        packet = json.loads(data.decode("utf-8"))
        print("<< " + json.dumps(packet, ensure_ascii=False), flush=True)
        if packet.get("type") == "WELCOME":
            welcome_at = time.monotonic()

    if not leave_sent:
        send({"type": "LEAVE"})
    sock.close()
    print("peer done", flush=True)


if __name__ == "__main__":
    main()
