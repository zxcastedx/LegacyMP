using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LegacyMP;

internal sealed class RelayServer : IDisposable
{
	private sealed class Peer
	{
		public string Id;

		public string Nick;

		public string Room;

		public string Role;

		public string Password;

		public int PlayerLimit;

		public IPEndPoint Address;

		public DateTime Seen;

		public DateTime Window;

		public int Packets;

		public long LastSeq = -1L;
	}

	private sealed class Checkpoint
	{
		public string Id;

		public int Stage;

		public object[] Position;

		public readonly HashSet<string> Hits = new HashSet<string>();

		public object Snapshot()
		{
			return new
			{
				id = Id,
				stage = Stage,
				position = Position,
				hits = new List<string>(Hits)
			};
		}
	}

	private readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();

	private readonly Dictionary<string, Checkpoint> checkpoints = new Dictionary<string, Checkpoint>();

	private readonly Dictionary<string, int> checkpointStages = new Dictionary<string, int>();

	private readonly Dictionary<string, Dictionary<string, object>> spawnPoints = new Dictionary<string, Dictionary<string, object>>();

	private readonly JavaScriptSerializer json = new JavaScriptSerializer();

	private readonly Action<string> report;

	private UdpClient udp;

	private Thread thread;

	private volatile bool running;

	public bool Running => running;

	public int Port { get; private set; }

	public RelayServer(Action<string> report)
	{
		this.report = report;
		json.MaxJsonLength = 4096;
	}

	private static string Key(IPEndPoint ep)
	{
		return string.Concat(ep.Address, ":", ep.Port);
	}

	private static object Get(Dictionary<string, object> packet, string key)
	{
		if (!packet.TryGetValue(key, out var value))
		{
			return null;
		}
		return value;
	}

	private static string Str(object value)
	{
		if (value != null)
		{
			return Convert.ToString(value);
		}
		return "";
	}

	private static long Number(object value, long fallback)
	{
		if (value == null)
		{
			return fallback;
		}
		try
		{
			return Convert.ToInt64(value);
		}
		catch
		{
			return fallback;
		}
	}

	private static bool IsToken(string value, int maximum)
	{
		if (value.Length < 1 || value.Length > maximum)
		{
			return false;
		}
		foreach (char c in value)
		{
			if ((c < 'A' || c > 'Z') && (c < '0' || c > '9'))
			{
				return false;
			}
		}
		return true;
	}

	private static bool IsPosition(object[] value)
	{
		if (value == null || value.Length != 3)
		{
			return false;
		}
		foreach (object obj in value)
		{
			if (!(obj is int) && !(obj is long) && !(obj is double) && !(obj is float) && !(obj is decimal))
			{
				return false;
			}
			double num;
			try
			{
				num = Convert.ToDouble(obj);
			}
			catch
			{
				return false;
			}
			if (double.IsNaN(num) || double.IsInfinity(num) || Math.Abs(num) > 1000000.0)
			{
				return false;
			}
		}
		return true;
	}

	public void Start(int port)
	{
		if (running)
		{
			if (Port != port)
			{
				throw new InvalidOperationException("Server already uses port " + Port);
			}
			return;
		}
		try
		{
			udp = new UdpClient(new IPEndPoint(IPAddress.Any, port));
		}
		catch (SocketException ex)
		{
			LauncherLog.Write("Error: UDP bind " + port + " " + ex);
			throw new InvalidOperationException("UDP port unavailable: " + port, ex);
		}
		udp.Client.ReceiveTimeout = 500;
		Port = port;
		running = true;
		thread = new Thread(Run)
		{
			IsBackground = true,
			Name = "LegacyMP UDP relay"
		};
		thread.Start();
		report("Listening: " + port);
	}

	private void Send(IPEndPoint address, object value)
	{
		try
		{
			byte[] bytes = Encoding.UTF8.GetBytes(json.Serialize(value));
			if (bytes.Length <= 4096)
			{
				udp.Send(bytes, bytes.Length, address);
			}
		}
		catch (Exception ex)
		{
			LauncherLog.Write("Error: UDP send " + ex);
			report("Error: UDP send");
		}
	}

	private void Error(IPEndPoint address, string message)
	{
		Send(address, new
		{
			type = "ERROR",
			message = message,
			server_time = DateTime.UtcNow.Ticks / 10000
		});
	}

	private void Broadcast(Peer source, object packet)
	{
		foreach (Peer value in peers.Values)
		{
			if (value.Room == source.Room && value.Id != source.Id)
			{
				Send(value.Address, packet);
			}
		}
	}

	private void Remove(Peer peer, string reason)
	{
		peers.Remove(Key(peer.Address));
		Broadcast(peer, new
		{
			type = "PEER_LEFT",
			player_id = peer.Id,
			nickname = peer.Nick,
			reason = reason,
			server_time = DateTime.UtcNow.Ticks / 10000
		});
		if (peer.Role == "HOST")
		{
			foreach (Peer value in peers.Values)
			{
				if (!(value.Room == peer.Room))
				{
					continue;
				}
				value.Role = "HOST";
				foreach (Peer value2 in peers.Values)
				{
					if (value2.Room == value.Room)
					{
						Send(value2.Address, new
						{
							type = "ROLE_CHANGED",
							player_id = value.Id,
							role = value.Role,
							server_time = DateTime.UtcNow.Ticks / 10000
						});
					}
				}
				break;
			}
		}
		bool flag = true;
		foreach (Peer value3 in peers.Values)
		{
			if (value3.Room == peer.Room)
			{
				flag = false;
				break;
			}
		}
		if (flag)
		{
			checkpoints.Remove(peer.Room);
			checkpointStages.Remove(peer.Room);
			spawnPoints.Remove(peer.Room);
		}
		report("Left: " + peer.Nick);
	}

	private void Sweep()
	{
		List<Peer> list = new List<Peer>();
		foreach (Peer value in peers.Values)
		{
			if ((DateTime.UtcNow - value.Seen).TotalSeconds > 20.0)
			{
				list.Add(value);
			}
		}
		foreach (Peer item in list)
		{
			Remove(item, "timeout");
		}
	}

	private void Hello(IPEndPoint address, Dictionary<string, object> packet)
	{
		if (Number(Get(packet, "version"), -1L) != 1)
		{
			Error(address, "Protocol mismatch; server=1");
			return;
		}
		string text = Str(Get(packet, "room")).Trim().ToUpperInvariant();
		string text2 = Str(Get(packet, "nickname")).Trim();
		string text3 = Str(Get(packet, "password"));
		if (!IsToken(text, 16))
		{
			Error(address, "Room code must be 1-16 letters or digits");
			return;
		}
		if (text2.Length == 0 || text2.Length > 24)
		{
			Error(address, "Nickname must be 1-24 characters");
			return;
		}
		if (Encoding.UTF8.GetByteCount(text3) > 32 || text3.IndexOfAny(new char[3] { '\r', '\n', '\t' }) >= 0)
		{
			Error(address, "Invalid room password");
			return;
		}
		int num = (int)Number(Get(packet, "player_limit"), 10L);
		if (num < 2 || num > 10)
		{
			Error(address, "Invalid player limit");
			return;
		}
		string key = Key(address);
		if (peers.TryGetValue(key, out var value))
		{
			if (value.Room == text && value.Nick == text2 && value.Password == text3)
			{
				value.Seen = DateTime.UtcNow;
				Welcome(value);
				return;
			}
			Remove(value, "rejoined");
		}
		int num2 = 0;
		int num3 = num;
		bool flag = false;
		foreach (Peer value2 in peers.Values)
		{
			if (value2.Room == text)
			{
				flag = true;
				if (value2.Password != text3)
				{
					Error(address, "Room password");
					return;
				}
				num2++;
				num3 = value2.PlayerLimit;
			}
		}
		if (!flag && Get(packet, "create") is bool && !(bool)Get(packet, "create"))
		{
			Error(address, "Room not found");
			return;
		}
		if (num2 >= num3)
		{
			Error(address, "Room full");
			return;
		}
		HashSet<string> hashSet = new HashSet<string>();
		foreach (Peer value3 in peers.Values)
		{
			if (value3.Room == text)
			{
				hashSet.Add(value3.Role);
			}
		}
		int i;
		for (i = 2; hashSet.Contains("PLAYER " + i); i++)
		{
		}
		Peer peer = new Peer();
		peer.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
		peer.Nick = text2;
		peer.Room = text;
		peer.Role = ((num2 == 0) ? "HOST" : ("PLAYER " + i));
		peer.PlayerLimit = num3;
		peer.Password = text3;
		peer.Address = address;
		peer.Seen = DateTime.UtcNow;
		peer.Window = DateTime.UtcNow;
		Peer peer2 = peer;
		peers[key] = peer2;
		Welcome(peer2);
		Broadcast(peer2, new
		{
			type = "PEER_JOINED",
			player_id = peer2.Id,
			nickname = peer2.Nick,
			role = peer2.Role,
			server_time = DateTime.UtcNow.Ticks / 10000
		});
		report("Joined: " + text2);
	}

	private void Welcome(Peer player)
	{
		List<object> list = new List<object>();
		checkpoints.TryGetValue(player.Room, out var value);
		spawnPoints.TryGetValue(player.Room, out var value2);
		foreach (Peer value3 in peers.Values)
		{
			if (value3.Id != player.Id && value3.Room == player.Room)
			{
				list.Add(new
				{
					player_id = value3.Id,
					nickname = value3.Nick,
					role = value3.Role
				});
			}
		}
		Send(player.Address, new
		{
			type = "WELCOME",
			version = 1,
			player_id = player.Id,
			room = player.Room,
			role = player.Role,
			max_players = player.PlayerLimit,
			players = list,
			checkpoint = value?.Snapshot(),
			spawn_point = value2,
			server_time = DateTime.UtcNow.Ticks / 10000
		});
	}

	private void Process(IPEndPoint address, byte[] data)
	{
		if (data.Length == 0 || data.Length > 4096)
		{
			return;
		}
		Dictionary<string, object> dictionary;
		try
		{
			dictionary = json.DeserializeObject(Encoding.UTF8.GetString(data)) as Dictionary<string, object>;
		}
		catch
		{
			return;
		}
		if (dictionary == null)
		{
			return;
		}
		string text = Str(Get(dictionary, "type"));
		if (text == "HELLO")
		{
			Hello(address, dictionary);
			return;
		}
		if (!peers.TryGetValue(Key(address), out var value))
		{
			Error(address, "Send HELLO before other packets");
			return;
		}
		DateTime utcNow = DateTime.UtcNow;
		if ((utcNow - value.Window).TotalSeconds >= 1.0)
		{
			value.Window = utcNow;
			value.Packets = 0;
		}
		if (++value.Packets > 120)
		{
			return;
		}
		value.Seen = utcNow;
		switch (text)
		{
		case "PING":
			Send(address, new
			{
				type = "PONG",
				seq = Get(dictionary, "seq"),
				client_time = Get(dictionary, "client_time"),
				server_time = utcNow.Ticks / 10000
			});
			return;
		case "STATE":
		{
			Dictionary<string, object> dictionary3 = Get(dictionary, "state") as Dictionary<string, object>;
			long num2 = Number(Get(dictionary, "seq"), -1L);
			if (dictionary3 != null && num2 > value.LastSeq)
			{
				value.LastSeq = num2;
				Broadcast(value, new
				{
					type = "PEER_STATE",
					player_id = value.Id,
					seq = num2,
					client_time = Get(dictionary, "client_time"),
					server_time = utcNow.Ticks / 10000,
					state = dictionary3
				});
			}
			return;
		}
		case "TRAFFIC_STATE":
			if (value.Role == "HOST")
			{
				Dictionary<string, object> dictionary2 = Get(dictionary, "state") as Dictionary<string, object>;
				string text2 = Str(Get(dictionary, "traffic_id"));
				long num = Number(Get(dictionary, "seq"), -1L);
				if (dictionary2 != null && num >= 0 && IsToken(text2, 12))
				{
					Broadcast(value, new
					{
						type = "TRAFFIC_STATE",
						player_id = value.Id,
						traffic_id = text2,
						seq = num,
						server_time = utcNow.Ticks / 10000,
						state = dictionary2
					});
				}
				return;
			}
			break;
		}
		if (text == "QUICK")
		{
			long num3 = Number(Get(dictionary, "code"), 0L);
			if (num3 >= 1 && num3 <= 6)
			{
				Broadcast(value, new
				{
					type = "QUICK",
					player_id = value.Id,
					nickname = value.Nick,
					code = num3,
					server_time = utcNow.Ticks / 10000
				});
			}
		}
		else if (text == "TRAFFIC_CLEAR" && value.Role == "HOST")
		{
			Broadcast(value, new
			{
				type = "TRAFFIC_CLEAR",
				player_id = value.Id,
				server_time = utcNow.Ticks / 10000
			});
		}
		else if (text == "MARKER")
		{
			object[] array = Get(dictionary, "position") as object[];
			string text3 = Str(Get(dictionary, "label"));
			if (array != null && array.Length == 3 && text3.Length <= 24)
			{
				Broadcast(value, new
				{
					type = "MARKER",
					player_id = value.Id,
					position = array,
					label = text3,
					server_time = utcNow.Ticks / 10000
				});
			}
		}
		else if (text == "TIME_OF_DAY" && value.Role == "HOST")
		{
			if (Get(dictionary, "value") is Dictionary<string, object> dictionary4)
			{
				double num4;
				try
				{
					num4 = Convert.ToDouble(Get(dictionary4, "time"));
				}
				catch
				{
					return;
				}
				if (!(num4 < 0.0) && !(num4 > 1.0) && !double.IsNaN(num4))
				{
					Broadcast(value, new
					{
						type = "TIME_OF_DAY",
						player_id = value.Id,
						value = dictionary4,
						server_time = utcNow.Ticks / 10000
					});
				}
			}
		}
		else if (text == "GROUP_TELEPORT" && value.Role == "HOST")
		{
			if (Get(dictionary, "pose") is Dictionary<string, object> pose)
			{
				Broadcast(value, new
				{
					type = "GROUP_TELEPORT",
					player_id = value.Id,
					pose = pose,
					server_time = utcNow.Ticks / 10000
				});
			}
		}
		else if (text == "SPAWN_POINT" && value.Role == "HOST")
		{
			if (Get(dictionary, "pose") is Dictionary<string, object> dictionary5 && IsPosition(Get(dictionary5, "position") as object[]) && IsPosition(Get(dictionary5, "front") as object[]) && IsPosition(Get(dictionary5, "up") as object[]))
			{
				spawnPoints[value.Room] = dictionary5;
				Broadcast(value, new
				{
					type = "SPAWN_POINT",
					player_id = value.Id,
					pose = dictionary5
				});
			}
		}
		else if (text == "CHECKPOINT" && value.Role == "HOST")
		{
			object[] array2 = Get(dictionary, "position") as object[];
			if (IsPosition(array2))
			{
				checkpointStages.TryGetValue(value.Room, out var value2);
				value2 = Math.Min(value2 + 1, 1000);
				checkpointStages[value.Room] = value2;
				Checkpoint checkpoint = new Checkpoint();
				checkpoint.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
				checkpoint.Stage = value2;
				checkpoint.Position = array2;
				Checkpoint checkpoint2 = checkpoint;
				checkpoints[value.Room] = checkpoint2;
				object obj3 = new
				{
					type = "CHECKPOINT",
					checkpoint = checkpoint2.Snapshot(),
					server_time = utcNow.Ticks / 10000
				};
				Send(value.Address, obj3);
				Broadcast(value, obj3);
			}
		}
		else if (text == "CHECKPOINT_HIT")
		{
			if (checkpoints.TryGetValue(value.Room, out var value3) && !(Str(Get(dictionary, "id")) != value3.Id))
			{
				bool flag = value3.Hits.Add(value.Id);
				object obj4 = new
				{
					type = "CHECKPOINT_HIT",
					id = value3.Id,
					player_id = value.Id,
					server_time = utcNow.Ticks / 10000
				};
				Send(value.Address, obj4);
				if (flag)
				{
					Broadcast(value, obj4);
				}
			}
		}
		else if (text == "LEAVE")
		{
			Remove(value, "left");
		}
		else
		{
			Error(address, "Unknown packet type");
		}
	}

	private void Run()
	{
		while (running)
		{
			try
			{
				IPEndPoint remoteEP = new IPEndPoint(IPAddress.Any, 0);
				byte[] data = udp.Receive(ref remoteEP);
				Process(remoteEP, data);
			}
			catch (SocketException ex)
			{
				if (running && ex.SocketErrorCode != SocketError.TimedOut && ex.SocketErrorCode != SocketError.ConnectionReset)
				{
					LauncherLog.Write("Error: UDP receive " + ex);
					report("Error: UDP receive");
				}
			}
			catch (ObjectDisposedException)
			{
				break;
			}
			catch (Exception ex3)
			{
				LauncherLog.Write("Error: relay " + ex3);
				report("Error: relay");
			}
			if (running)
			{
				Sweep();
			}
		}
	}

	public void Dispose()
	{
		running = false;
		if (udp != null)
		{
			udp.Close();
		}
		if (thread != null && thread.IsAlive)
		{
			thread.Join(1000);
		}
		peers.Clear();
		checkpoints.Clear();
	}
}
