#!/usr/bin/env python3
"""LegacyMP UDP relay test client with automatic heartbeat.

Run two copies:
  python tools/test_client.py --nick PlayerA --room TEST
  python tools/test_client.py --nick PlayerB --room TEST

Commands: state, ping, quit
"""
import argparse
import json
import socket
import threading
import time

def send_packet(sock, packet):
    try:
        sock.send(json.dumps(packet, separators=(",", ":")).encode("utf-8"))
    except OSError:
        pass

def receiver(sock, stop_event):
    while not stop_event.is_set():
        try:
            data = sock.recv(4096)
            packet = json.loads(data.decode("utf-8"))
            print("\n<<", json.dumps(packet, ensure_ascii=False))
            print("> ", end="", flush=True)
        except socket.timeout:
            continue
        except OSError:
            return
        except Exception as exc:
            print("\n[receive error]", exc)

def heartbeat(sock, stop_event):
    seq = 0
    while not stop_event.wait(2.0):
        seq += 1
        send_packet(sock, {
            "type": "PING",
            "seq": seq,
            "client_time": int(time.monotonic() * 1000)
        })

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=27015)
    ap.add_argument("--nick", default="TestPlayer")
    ap.add_argument("--room", default="TEST")
    args = ap.parse_args()

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.settimeout(0.5)
    sock.connect((args.host, args.port))
    stop_event = threading.Event()

    send_packet(sock, {
        "type": "HELLO",
        "version": 1,
        "room": args.room,
        "nickname": args.nick
    })

    threading.Thread(target=receiver, args=(sock, stop_event), daemon=True).start()
    threading.Thread(target=heartbeat, args=(sock, stop_event), daemon=True).start()

    print(f"Connecting as {args.nick} to room {args.room} at {args.host}:{args.port}")
    print("Heartbeat: automatic every 2 seconds. Commands: state, ping, quit")
    seq = 0
    try:
        while True:
            command = input("> ").strip().lower()
            if command == "quit":
                send_packet(sock, {"type": "LEAVE"})
                break
            elif command == "ping":
                seq += 1
                send_packet(sock, {
                    "type": "PING",
                    "seq": seq,
                    "client_time": int(time.monotonic() * 1000)
                })
            elif command == "state":
                seq += 1
                demo_state = {
                    "position": [1.0, 2.0, 3.0],
                    "rotation": [0.0, 0.0, 0.0, 1.0],
                    "velocity": [4.0, 0.0, 0.0],
                    "vehicle": "etk800"
                }
                send_packet(sock, {
                    "type": "STATE",
                    "seq": seq,
                    "client_time": int(time.monotonic() * 1000),
                    "state": demo_state
                })
            elif command:
                print("Commands: state, ping, quit")
    except (KeyboardInterrupt, EOFError):
        pass
    finally:
        stop_event.set()
        sock.close()

if __name__ == "__main__":
    main()
