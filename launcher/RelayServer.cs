using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LegacyMP
{
    internal sealed class RelayServer : IDisposable
    {
        private sealed class Peer
        {
            public string Id, Nick, Room, Role, Password;
            public int PlayerLimit;
            public IPEndPoint Address;
            public DateTime Seen, Window;
            public int Packets;
            public long LastSeq = -1;
        }

        private sealed class Checkpoint
        {
            public string Id;
            public int Stage;
            public object[] Position;
            public readonly HashSet<string> Hits = new HashSet<string>();
            public object Snapshot()
            {
                return new { id = Id, stage = Stage, position = Position, hits = new List<string>(Hits) };
            }
        }

        private readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();
        private readonly Dictionary<string, Checkpoint> checkpoints = new Dictionary<string, Checkpoint>();
        private readonly Dictionary<string, int> checkpointStages = new Dictionary<string, int>();
        private readonly Dictionary<string, Dictionary<string, object>> spawnPoints =
            new Dictionary<string, Dictionary<string, object>>();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly Action<string> report;
        private UdpClient udp;
        private Thread thread;
        private volatile bool running;
        public bool Running { get { return running; } }
        public int Port { get; private set; }

        public RelayServer(Action<string> report)
        {
            this.report = report;
            json.MaxJsonLength = 4096;
        }

        private static string Key(IPEndPoint ep) { return ep.Address + ":" + ep.Port; }
        private static object Get(Dictionary<string, object> packet, string key)
        {
            object value;
            return packet.TryGetValue(key, out value) ? value : null;
        }
        private static string Str(object value) { return value == null ? "" : Convert.ToString(value); }
        private static long Number(object value, long fallback)
        {
            if (value == null) return fallback;
            try { return Convert.ToInt64(value); }
            catch { return fallback; }
        }
        private static bool IsToken(string value, int maximum)
        {
            if (value.Length < 1 || value.Length > maximum) return false;
            foreach (char ch in value)
                if (!((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'))) return false;
            return true;
        }

        private static bool IsPosition(object[] value)
        {
            if (value == null || value.Length != 3) return false;
            foreach (object item in value)
            {
                if (!(item is int || item is long || item is double || item is float || item is decimal)) return false;
                double number;
                try { number = Convert.ToDouble(item); }
                catch { return false; }
                if (double.IsNaN(number) || double.IsInfinity(number) || Math.Abs(number) > 1000000) return false;
            }
            return true;
        }

        public void Start(int port)
        {
            if (running)
            {
                if (Port != port) throw new InvalidOperationException("Server already uses port " + Port);
                return;
            }
            try { udp = new UdpClient(new IPEndPoint(IPAddress.Any, port)); }
            catch (SocketException ex)
            {
                LauncherLog.Write("Error: UDP bind " + port + " " + ex);
                throw new InvalidOperationException("UDP port unavailable: " + port, ex);
            }
            udp.Client.ReceiveTimeout = 500;
            Port = port;
            running = true;
            thread = new Thread(Run) { IsBackground = true, Name = "LegacyMP UDP relay" };
            thread.Start();
            report("Listening: " + port);
        }

        private void Send(IPEndPoint address, object value)
        {
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(json.Serialize(value));
                if (data.Length <= 4096) udp.Send(data, data.Length, address);
            }
            catch (Exception ex) { LauncherLog.Write("Error: UDP send " + ex); report("Error: UDP send"); }
        }

        private void Error(IPEndPoint address, string message)
        {
            Send(address, new { type = "ERROR", message = message, server_time = DateTime.UtcNow.Ticks / 10000 });
        }

        private void Broadcast(Peer source, object packet)
        {
            foreach (Peer peer in peers.Values)
                if (peer.Room == source.Room && peer.Id != source.Id) Send(peer.Address, packet);
        }

        private void Remove(Peer peer, string reason)
        {
            peers.Remove(Key(peer.Address));
            Broadcast(peer, new { type = "PEER_LEFT", player_id = peer.Id,
                nickname = peer.Nick, reason = reason, server_time = DateTime.UtcNow.Ticks / 10000 });
            if (peer.Role == "HOST")
            {
                foreach (Peer next in peers.Values)
                    if (next.Room == peer.Room)
                    {
                        next.Role = "HOST";
                        foreach (Peer recipient in peers.Values)
                            if (recipient.Room == next.Room)
                                Send(recipient.Address, new { type = "ROLE_CHANGED", player_id = next.Id,
                                    role = next.Role, server_time = DateTime.UtcNow.Ticks / 10000 });
                        break;
                    }
            }
            bool roomEmpty = true;
            foreach (Peer remaining in peers.Values)
                if (remaining.Room == peer.Room) { roomEmpty = false; break; }
            if (roomEmpty) { checkpoints.Remove(peer.Room); checkpointStages.Remove(peer.Room); spawnPoints.Remove(peer.Room); }
            report("Left: " + peer.Nick);
        }

        private void Sweep()
        {
            var expired = new List<Peer>();
            foreach (Peer peer in peers.Values)
                if ((DateTime.UtcNow - peer.Seen).TotalSeconds > 8) expired.Add(peer);
            foreach (Peer peer in expired) Remove(peer, "timeout");
        }

        private void Hello(IPEndPoint address, Dictionary<string, object> packet)
        {
            if (Number(Get(packet, "version"), -1) != 1) { Error(address, "Protocol mismatch; server=1"); return; }
            string room = Str(Get(packet, "room")).Trim().ToUpperInvariant();
            string nickname = Str(Get(packet, "nickname")).Trim();
            string password = Str(Get(packet, "password"));
            if (!IsToken(room, 16)) { Error(address, "Room code must be 1-16 letters or digits"); return; }
            if (nickname.Length == 0 || nickname.Length > 24) { Error(address, "Nickname must be 1-24 characters"); return; }
            if (Encoding.UTF8.GetByteCount(password) > 32 || password.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0)
            { Error(address, "Invalid room password"); return; }
            int requestedLimit = (int)Number(Get(packet, "player_limit"), 10);
            if (requestedLimit < 2 || requestedLimit > 10) { Error(address, "Invalid player limit"); return; }
            string key = Key(address);
            Peer old;
            if (peers.TryGetValue(key, out old))
            {
                if (old.Room == room && old.Nick == nickname && old.Password == password)
                {
                    old.Seen = DateTime.UtcNow;
                    Welcome(old);
                    return;
                }
                Remove(old, "rejoined");
            }
            int roomPlayers = 0, roomLimit = requestedLimit;
            bool roomExists = false;
            foreach (Peer peer in peers.Values)
                if (peer.Room == room) {
                    roomExists = true;
                    if (peer.Password != password) { Error(address, "Room password"); return; }
                    roomPlayers++; roomLimit = peer.PlayerLimit;
                }
            if (!roomExists && Get(packet, "create") is bool && !(bool)Get(packet, "create"))
            { Error(address, "Room not found"); return; }
            if (roomPlayers >= roomLimit) { Error(address, "Room full"); return; }
            var usedRoles = new HashSet<string>();
            foreach (Peer peer in peers.Values) if (peer.Room == room) usedRoles.Add(peer.Role);
            int slot = 2;
            while (usedRoles.Contains("PLAYER " + slot)) slot++;
            Peer player = new Peer { Id = Guid.NewGuid().ToString("N").Substring(0, 8), Nick = nickname,
                Room = room, Role = roomPlayers == 0 ? "HOST" : "PLAYER " + slot,
                PlayerLimit = roomLimit, Password = password,
                Address = address, Seen = DateTime.UtcNow, Window = DateTime.UtcNow };
            peers[key] = player;
            Welcome(player);
            Broadcast(player, new { type = "PEER_JOINED", player_id = player.Id,
                nickname = player.Nick, role = player.Role, server_time = DateTime.UtcNow.Ticks / 10000 });
            report("Joined: " + nickname);
        }

        private void Welcome(Peer player)
        {
            var existing = new List<object>();
            Checkpoint checkpoint;
            checkpoints.TryGetValue(player.Room, out checkpoint);
            Dictionary<string, object> spawnPoint;
            spawnPoints.TryGetValue(player.Room, out spawnPoint);
            foreach (Peer peer in peers.Values)
                if (peer.Id != player.Id && peer.Room == player.Room)
                    existing.Add(new { player_id = peer.Id, nickname = peer.Nick, role = peer.Role });
            Send(player.Address, new { type = "WELCOME", version = 1, player_id = player.Id,
                room = player.Room, role = player.Role, max_players = player.PlayerLimit,
                players = existing, checkpoint = checkpoint == null ? null : checkpoint.Snapshot(),
                spawn_point = spawnPoint,
                server_time = DateTime.UtcNow.Ticks / 10000 });
        }

        private void Process(IPEndPoint address, byte[] data)
        {
            if (data.Length == 0 || data.Length > 4096) return;
            Dictionary<string, object> packet;
            try { packet = json.DeserializeObject(Encoding.UTF8.GetString(data)) as Dictionary<string, object>; }
            catch { return; }
            if (packet == null) return;
            string kind = Str(Get(packet, "type"));
            if (kind == "HELLO") { Hello(address, packet); return; }
            Peer player;
            if (!peers.TryGetValue(Key(address), out player)) { Error(address, "Send HELLO before other packets"); return; }
            DateTime now = DateTime.UtcNow;
            if ((now - player.Window).TotalSeconds >= 1) { player.Window = now; player.Packets = 0; }
            if (++player.Packets > 120) return;
            player.Seen = now;
            if (kind == "PING")
            {
                Send(address, new { type = "PONG", seq = Get(packet, "seq"),
                    client_time = Get(packet, "client_time"), server_time = now.Ticks / 10000 });
            }
            else if (kind == "STATE")
            {
                var state = Get(packet, "state") as Dictionary<string, object>;
                long seq = Number(Get(packet, "seq"), -1);
                if (state == null || seq <= player.LastSeq) return;
                player.LastSeq = seq;
                Broadcast(player, new { type = "PEER_STATE", player_id = player.Id, seq = seq,
                    client_time = Get(packet, "client_time"), server_time = now.Ticks / 10000,
                    state = state });
            }
            else if (kind == "TRAFFIC_STATE" && player.Role == "HOST")
            {
                var state = Get(packet, "state") as Dictionary<string, object>;
                string trafficId = Str(Get(packet, "traffic_id"));
                long seq = Number(Get(packet, "seq"), -1);
                if (state == null || seq < 0 || !IsToken(trafficId, 12)) return;
                Broadcast(player, new { type = "TRAFFIC_STATE", player_id = player.Id,
                    traffic_id = trafficId, seq = seq, server_time = now.Ticks / 10000,
                    state = state });
            }
            else if (kind == "QUICK")
            {
                long code = Number(Get(packet, "code"), 0);
                if (code < 1 || code > 6) return;
                Broadcast(player, new { type = "QUICK", player_id = player.Id,
                    nickname = player.Nick, code = code, server_time = now.Ticks / 10000 });
            }
            else if (kind == "TRAFFIC_CLEAR" && player.Role == "HOST")
                Broadcast(player, new { type = "TRAFFIC_CLEAR", player_id = player.Id,
                    server_time = now.Ticks / 10000 });
            else if (kind == "MARKER")
            {
                var position = Get(packet, "position") as object[];
                string label = Str(Get(packet, "label"));
                if (position == null || position.Length != 3 || label.Length > 24) return;
                Broadcast(player, new { type = "MARKER", player_id = player.Id,
                    position = position, label = label, server_time = now.Ticks / 10000 });
            }
            else if (kind == "TIME_OF_DAY" && player.Role == "HOST")
            {
                var value = Get(packet, "value") as Dictionary<string, object>;
                if (value == null) return;
                double time;
                try { time = Convert.ToDouble(Get(value, "time")); }
                catch { return; }
                if (time < 0 || time > 1 || double.IsNaN(time)) return;
                Broadcast(player, new { type = "TIME_OF_DAY", player_id = player.Id,
                    value = value, server_time = now.Ticks / 10000 });
            }
            else if (kind == "GROUP_TELEPORT" && player.Role == "HOST")
            {
                var pose = Get(packet, "pose") as Dictionary<string, object>;
                if (pose == null) return;
                Broadcast(player, new { type = "GROUP_TELEPORT", player_id = player.Id,
                    pose = pose, server_time = now.Ticks / 10000 });
            }
            else if (kind == "SPAWN_POINT" && player.Role == "HOST")
            {
                var pose = Get(packet, "pose") as Dictionary<string, object>;
                if (pose == null || !IsPosition(Get(pose, "position") as object[]) ||
                    !IsPosition(Get(pose, "front") as object[]) ||
                    !IsPosition(Get(pose, "up") as object[])) return;
                spawnPoints[player.Room] = pose;
                Broadcast(player, new { type = "SPAWN_POINT", player_id = player.Id, pose = pose });
            }
            else if (kind == "CHECKPOINT" && player.Role == "HOST")
            {
                var position = Get(packet, "position") as object[];
                if (!IsPosition(position)) return;
                int stage;
                checkpointStages.TryGetValue(player.Room, out stage);
                stage = Math.Min(stage + 1, 1000);
                checkpointStages[player.Room] = stage;
                var checkpoint = new Checkpoint { Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                    Stage = stage, Position = position };
                checkpoints[player.Room] = checkpoint;
                object update = new { type = "CHECKPOINT", checkpoint = checkpoint.Snapshot(),
                    server_time = now.Ticks / 10000 };
                Send(player.Address, update);
                Broadcast(player, update);
            }
            else if (kind == "CHECKPOINT_HIT")
            {
                Checkpoint checkpoint;
                if (!checkpoints.TryGetValue(player.Room, out checkpoint) ||
                    Str(Get(packet, "id")) != checkpoint.Id) return;
                bool fresh = checkpoint.Hits.Add(player.Id);
                object update = new { type = "CHECKPOINT_HIT", id = checkpoint.Id,
                    player_id = player.Id, server_time = now.Ticks / 10000 };
                Send(player.Address, update);
                if (fresh) Broadcast(player, update);
            }
            else if (kind == "LEAVE") Remove(player, "left");
            else Error(address, "Unknown packet type");
        }

        private void Run()
        {
            while (running)
            {
                try
                {
                    IPEndPoint address = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = udp.Receive(ref address);
                    Process(address, data);
                }
                catch (SocketException ex)
                {
                    if (running && ex.SocketErrorCode != SocketError.TimedOut &&
                        ex.SocketErrorCode != SocketError.ConnectionReset) {
                        LauncherLog.Write("Error: UDP receive " + ex);
                        report("Error: UDP receive");
                    }
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex) { LauncherLog.Write("Error: relay " + ex); report("Error: relay"); }
                if (running) Sweep();
            }
        }

        public void Dispose()
        {
            running = false;
            if (udp != null) udp.Close();
            if (thread != null && thread.IsAlive) thread.Join(1000);
            peers.Clear();
            checkpoints.Clear();
        }
    }
}
