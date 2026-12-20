#!/usr/bin/env python3
"""LegacyMP UDP relay server.

Python 3.10+, standard library only.
Run: python server.py --host 0.0.0.0 --port 27015
"""
from __future__ import annotations

import argparse
import json
import logging
import math
import secrets
import signal
import socket
import threading
import time
from dataclasses import dataclass, field
from typing import Any

PROTOCOL_VERSION = 1
MAX_PACKET_BYTES = 4096
MAX_PLAYERS_PER_ROOM = 10
CLIENT_TIMEOUT_SECONDS = 20.0
SWEEP_INTERVAL_SECONDS = 1.0
MAX_PACKETS_PER_SECOND = 120


def now_ms() -> int:
    return int(time.monotonic() * 1000)


def encode(packet: dict[str, Any]) -> bytes:
    return json.dumps(packet, separators=(",", ":"), ensure_ascii=False).encode("utf-8")


def decode(data: bytes) -> dict[str, Any] | None:
    if not data or len(data) > MAX_PACKET_BYTES:
        return None
    try:
        value = json.loads(data.decode("utf-8"))
        return value if isinstance(value, dict) else None
    except (UnicodeDecodeError, json.JSONDecodeError):
        return None


@dataclass
class Player:
    player_id: str
    nickname: str
    address: tuple[str, int]
    room_code: str
    role: str = "PLAYER"
    joined_at: float = field(default_factory=time.monotonic)
    last_seen: float = field(default_factory=time.monotonic)
    last_state: dict[str, Any] | None = None
    last_seq: int = -1
    packet_window_start: float = field(default_factory=time.monotonic)
    packet_count: int = 0


@dataclass
class Room:
    code: str
    player_limit: int = MAX_PLAYERS_PER_ROOM
    password: str = ""
    players: dict[str, Player] = field(default_factory=dict)
    checkpoint: dict[str, Any] | None = None
    checkpoint_stage: int = 0
    spawn_point: dict[str, Any] | None = None


class RelayServer:
    def __init__(self, host: str, port: int):
        self.host = host
        self.port = port
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        self.rooms: dict[str, Room] = {}
        self.players_by_address: dict[tuple[str, int], Player] = {}
        self.lock = threading.RLock()
        self.running = False
        self.stats = {"received": 0, "sent": 0, "invalid": 0, "rate_limited": 0}

    def send(self, address: tuple[str, int], packet: dict[str, Any]) -> None:
        try:
            self.sock.sendto(encode(packet), address)
            self.stats["sent"] += 1
        except OSError as exc:
            logging.debug("send to %s failed: %s", address, exc)

    def send_error(self, address: tuple[str, int], message: str) -> None:
        self.send(address, {"type": "ERROR", "message": message, "server_time": now_ms()})

    def broadcast(self, room: Room, packet: dict[str, Any], exclude: str | None = None) -> None:
        for pid, player in list(room.players.items()):
            if pid != exclude:
                self.send(player.address, packet)

    def remove_player(self, player: Player, reason: str) -> None:
        room = self.rooms.get(player.room_code)
        if room is None or player.player_id not in room.players:
            return
        room.players.pop(player.player_id, None)
        self.players_by_address.pop(player.address, None)
        logging.info("LEFT room=%s nick=%s reason=%s", room.code, player.nickname, reason)
        self.broadcast(room, {
            "type": "PEER_LEFT",
            "player_id": player.player_id,
            "nickname": player.nickname,
            "reason": reason,
            "server_time": now_ms(),
        })
        if player.role == "HOST" and room.players:
            promoted = next(iter(room.players.values()))
            promoted.role = "HOST"
            self.broadcast(room, {"type": "ROLE_CHANGED", "player_id": promoted.player_id,
                                  "role": "HOST", "server_time": now_ms()})
        if not room.players:
            room.checkpoint = None
            self.rooms.pop(room.code, None)

    def rate_allowed(self, player: Player) -> bool:
        now = time.monotonic()
        if now - player.packet_window_start >= 1.0:
            player.packet_window_start = now
            player.packet_count = 0
        player.packet_count += 1
        return player.packet_count <= MAX_PACKETS_PER_SECOND

    def handle_hello(self, address: tuple[str, int], packet: dict[str, Any]) -> None:
        version = packet.get("version")
        room_code = str(packet.get("room", "")).strip().upper()
        nickname = str(packet.get("nickname", "")).strip()
        password = packet.get("password", "")
        player_limit = packet.get("player_limit", MAX_PLAYERS_PER_ROOM)
        if version != PROTOCOL_VERSION:
            self.send_error(address, f"Protocol mismatch; server={PROTOCOL_VERSION}")
            return
        if not room_code or len(room_code) > 16 or not all(c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789" for c in room_code):
            self.send_error(address, "Room code must be 1-16 letters or digits")
            return
        if not nickname or len(nickname.encode("utf-8")) > 24:
            self.send_error(address, "Invalid nickname")
            return
        if not isinstance(password, str) or len(password.encode("utf-8")) > 32 or any(c in password for c in "\r\n\t"):
            self.send_error(address, "Invalid room password")
            return
        if type(player_limit) is not int or not 2 <= player_limit <= MAX_PLAYERS_PER_ROOM:
            self.send_error(address, "Invalid player limit")
            return

        with self.lock:
            old = self.players_by_address.get(address)
            if old:
                if old.room_code == room_code and old.nickname == nickname and self.rooms[room_code].password == password:
                    old.last_seen = time.monotonic()
                    room = self.rooms[room_code]
                    existing = [{"player_id": p.player_id, "nickname": p.nickname, "role": p.role}
                                for p in room.players.values() if p.player_id != old.player_id]
                    self.send(address, {"type": "WELCOME", "version": PROTOCOL_VERSION,
                                        "player_id": old.player_id, "room": room_code,
                                        "role": old.role,
                                        "max_players": room.player_limit, "players": existing,
                                        "checkpoint": room.checkpoint,
                                        "spawn_point": room.spawn_point,
                                        "server_time": now_ms()})
                    return
                self.remove_player(old, "rejoined")
            if room_code not in self.rooms and packet.get("create") is False:
                self.send_error(address, "Room not found")
                return
            room = self.rooms.setdefault(room_code, Room(room_code, player_limit, password))
            if room.password != password:
                self.send_error(address, "Room password")
                return
            if len(room.players) >= room.player_limit:
                self.send_error(address, "Room full")
                if not room.players:
                    self.rooms.pop(room_code, None)
                return

            player_id = secrets.token_hex(4)
            used_roles = {p.role for p in room.players.values()}
            slot = next(n for n in range(2, MAX_PLAYERS_PER_ROOM + 1)
                        if f"PLAYER {n}" not in used_roles) if room.players else 0
            role = "HOST" if not room.players else f"PLAYER {slot}"
            player = Player(player_id, nickname, address, room_code, role)
            existing = [
                {"player_id": p.player_id, "nickname": p.nickname, "role": p.role}
                for p in room.players.values()
            ]
            room.players[player_id] = player
            self.players_by_address[address] = player

            self.send(address, {
                "type": "WELCOME",
                "version": PROTOCOL_VERSION,
                "player_id": player_id,
                "room": room_code,
                "role": role,
                "max_players": room.player_limit,
                "players": existing,
                "checkpoint": room.checkpoint,
                "spawn_point": room.spawn_point,
                "server_time": now_ms(),
            })
            self.broadcast(room, {
                "type": "PEER_JOINED",
                "player_id": player_id,
                "nickname": nickname,
                "role": role,
                "server_time": now_ms(),
            }, exclude=player_id)
            logging.info("JOIN room=%s nick=%s addr=%s:%d", room_code, nickname, *address)

    def handle_packet(self, address: tuple[str, int], packet: dict[str, Any]) -> None:
        kind = packet.get("type")
        if kind == "HELLO":
            self.handle_hello(address, packet)
            return

        with self.lock:
            player = self.players_by_address.get(address)
            if player is None:
                self.send_error(address, "Send HELLO before other packets")
                return
            if not self.rate_allowed(player):
                self.stats["rate_limited"] += 1
                return

            player.last_seen = time.monotonic()
            room = self.rooms.get(player.room_code)
            if room is None:
                self.remove_player(player, "room_missing")
                return

            if kind == "PING":
                self.send(address, {
                    "type": "PONG",
                    "seq": packet.get("seq"),
                    "client_time": packet.get("client_time"),
                    "server_time": now_ms(),
                })
            elif kind == "STATE":
                state = packet.get("state")
                seq = packet.get("seq")
                if not isinstance(state, dict) or type(seq) is not int or seq <= player.last_seq:
                    self.stats["invalid"] += 1
                    return
                player.last_seq = seq
                # Keep the payload bounded and opaque for now; Lua client validates its schema.
                player.last_state = {
                    "seq": packet.get("seq"),
                    "client_time": packet.get("client_time"),
                    "state": state,
                }
                self.broadcast(room, {
                    "type": "PEER_STATE",
                    "player_id": player.player_id,
                    "seq": packet.get("seq"),
                    "client_time": packet.get("client_time"),
                    "server_time": now_ms(),
                    "state": state,
                }, exclude=player.player_id)
            elif kind == "TRAFFIC_STATE" and player.role == "HOST":
                state = packet.get("state")
                traffic_id = packet.get("traffic_id")
                seq = packet.get("seq")
                if (not isinstance(state, dict) or type(seq) is not int or seq < 0 or
                        not isinstance(traffic_id, str) or not 1 <= len(traffic_id) <= 12 or
                        not all(c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789" for c in traffic_id)):
                    self.stats["invalid"] += 1
                    return
                self.broadcast(room, {"type": "TRAFFIC_STATE", "player_id": player.player_id,
                                      "traffic_id": traffic_id, "seq": seq,
                                      "server_time": now_ms(), "state": state},
                               exclude=player.player_id)
            elif kind == "QUICK":
                code = packet.get("code")
                if type(code) is not int or not 1 <= code <= 6:
                    self.stats["invalid"] += 1
                    return
                self.broadcast(room, {"type": "QUICK", "player_id": player.player_id,
                                      "nickname": player.nickname, "code": code,
                                      "server_time": now_ms()}, exclude=player.player_id)
            elif kind == "TRAFFIC_CLEAR" and player.role == "HOST":
                self.broadcast(room, {"type": "TRAFFIC_CLEAR", "player_id": player.player_id,
                                      "server_time": now_ms()}, exclude=player.player_id)
            elif kind == "MARKER":
                position = packet.get("position")
                label = packet.get("label", "Waypoint")
                if (not isinstance(position, list) or len(position) != 3 or
                        not all(isinstance(v, (int, float)) for v in position) or
                        not isinstance(label, str) or len(label.encode()) > 24):
                    self.stats["invalid"] += 1
                    return
                self.broadcast(room, {"type": "MARKER", "player_id": player.player_id,
                                      "position": position, "label": label,
                                      "server_time": now_ms()}, exclude=player.player_id)
            elif kind == "TIME_OF_DAY" and player.role == "HOST":
                value = packet.get("value")
                if (not isinstance(value, dict) or
                        not isinstance(value.get("time"), (int, float)) or
                        not 0 <= value["time"] <= 1):
                    self.stats["invalid"] += 1
                    return
                self.broadcast(room, {"type": "TIME_OF_DAY", "player_id": player.player_id,
                                      "value": value, "server_time": now_ms()},
                               exclude=player.player_id)
            elif kind == "GROUP_TELEPORT" and player.role == "HOST":
                pose = packet.get("pose")
                if not isinstance(pose, dict):
                    self.stats["invalid"] += 1
                    return
                for key in ("position", "front", "up"):
                    part = pose.get(key)
                    if (not isinstance(part, list) or len(part) != 3 or
                            not all(isinstance(v, (int, float)) for v in part)):
                        self.stats["invalid"] += 1
                        return
                self.broadcast(room, {"type": "GROUP_TELEPORT", "player_id": player.player_id,
                                      "pose": pose, "server_time": now_ms()},
                               exclude=player.player_id)
            elif kind == "SPAWN_POINT" and player.role == "HOST":
                pose = packet.get("pose")
                if not isinstance(pose, dict):
                    self.stats["invalid"] += 1
                    return
                for key in ("position", "front", "up"):
                    part = pose.get(key)
                    if (not isinstance(part, list) or len(part) != 3 or
                            not all(type(v) in (int, float) and math.isfinite(v) and abs(v) <= 1000000
                                    for v in part)):
                        self.stats["invalid"] += 1
                        return
                room.spawn_point = pose
                self.broadcast(room, {"type": "SPAWN_POINT", "player_id": player.player_id,
                                      "pose": pose}, exclude=player.player_id)
            elif kind == "CHECKPOINT" and player.role == "HOST":
                position = packet.get("position")
                if (not isinstance(position, list) or len(position) != 3 or
                        not all(type(v) in (int, float) and math.isfinite(v) and abs(v) <= 1000000
                                for v in position)):
                    self.stats["invalid"] += 1
                    return
                room.checkpoint_stage = min(room.checkpoint_stage + 1, 1000)
                room.checkpoint = {"id": secrets.token_hex(4), "stage": room.checkpoint_stage,
                                   "position": position, "hits": []}
                self.broadcast(room, {"type": "CHECKPOINT", "checkpoint": room.checkpoint,
                                      "server_time": now_ms()})
            elif kind == "CHECKPOINT_HIT":
                checkpoint = room.checkpoint
                if not checkpoint or packet.get("id") != checkpoint["id"]:
                    self.stats["invalid"] += 1
                    return
                fresh = player.player_id not in checkpoint["hits"]
                if fresh:
                    checkpoint["hits"].append(player.player_id)
                update = {"type": "CHECKPOINT_HIT", "id": checkpoint["id"],
                          "player_id": player.player_id, "server_time": now_ms()}
                self.send(player.address, update)
                if fresh:
                    self.broadcast(room, update, exclude=player.player_id)
            elif kind == "LEAVE":
                self.remove_player(player, "left")
            else:
                self.stats["invalid"] += 1
                self.send_error(address, "Unknown packet type")

    def sweep_loop(self) -> None:
        while self.running:
            time.sleep(SWEEP_INTERVAL_SECONDS)
            cutoff = time.monotonic() - CLIENT_TIMEOUT_SECONDS
            with self.lock:
                stale = [
                    p for room in self.rooms.values()
                    for p in list(room.players.values())
                    if p.last_seen < cutoff
                ]
                for player in stale:
                    self.remove_player(player, "timeout")

    def serve_forever(self) -> None:
        self.sock.bind((self.host, self.port))
        self.running = True
        threading.Thread(target=self.sweep_loop, daemon=True).start()
        logging.info("LegacyMP UDP relay listening on %s:%d", self.host, self.port)
        logging.info("Protocol v%d | max players/room=%d | timeout=%.1fs",
                     PROTOCOL_VERSION, MAX_PLAYERS_PER_ROOM, CLIENT_TIMEOUT_SECONDS)
        try:
            while self.running:
                try:
                    data, address = self.sock.recvfrom(MAX_PACKET_BYTES + 1)
                except OSError:
                    if not self.running:
                        break
                    raise
                self.stats["received"] += 1
                packet = decode(data)
                if packet is None:
                    self.stats["invalid"] += 1
                    continue
                self.handle_packet(address, packet)
        finally:
            self.running = False
            self.sock.close()

    def stop(self) -> None:
        self.running = False
        try:
            self.sock.close()
        except OSError:
            pass


def main() -> None:
    parser = argparse.ArgumentParser(description="LegacyMP UDP relay")
    parser.add_argument("--host", default="0.0.0.0")
    parser.add_argument("--port", type=int, default=27015)
    parser.add_argument("--verbose", action="store_true")
    args = parser.parse_args()
    logging.basicConfig(
        level=logging.DEBUG if args.verbose else logging.INFO,
        format="%(asctime)s [%(levelname)s] %(message)s",
        datefmt="%H:%M:%S",
    )
    server = RelayServer(args.host, args.port)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        logging.info("Stopping server...")
        server.stop()


if __name__ == "__main__":
    main()
