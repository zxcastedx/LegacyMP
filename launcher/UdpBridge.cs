using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace LegacyMP;

internal sealed class UdpBridge : IDisposable
{
	private readonly UdpClient local;

	private readonly UdpClient remote;

	private readonly Thread thread;

	private volatile bool running = true;

	private IPEndPoint game;

	internal int Port { get; private set; }

	internal UdpBridge(IPAddress host, int port)
	{
		local = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
		try
		{
			remote = new UdpClient();
			remote.Connect(host, port);
			Port = ((IPEndPoint)local.Client.LocalEndPoint).Port;
			thread = new Thread(Run)
			{
				IsBackground = true,
				Name = "LegacyMP UDP bridge"
			};
			thread.Start();
		}
		catch
		{
			local.Close();
			if (remote != null)
			{
				remote.Close();
			}
			throw;
		}
	}

	private void Run()
	{
		while (running)
		{
			try
			{
				List<Socket> list = new List<Socket>();
				list.Add(local.Client);
				list.Add(remote.Client);
				List<Socket> list2 = list;
				Socket.Select(list2, null, null, 100000);
				foreach (Socket item in list2)
				{
					IPEndPoint remoteEP = null;
					if (item == local.Client)
					{
						byte[] array = local.Receive(ref remoteEP);
						game = remoteEP;
						remote.Send(array, array.Length);
						continue;
					}
					byte[] array2 = remote.Receive(ref remoteEP);
					if (game != null)
					{
						local.Send(array2, array2.Length, game);
					}
				}
			}
			catch (ObjectDisposedException)
			{
				break;
			}
			catch (SocketException ex2)
			{
				if (!running)
				{
					break;
				}
				if (ex2.SocketErrorCode != SocketError.ConnectionReset)
				{
					LauncherLog.Write("Error: UDP bridge " + ex2.SocketErrorCode);
				}
			}
			catch (Exception ex3)
			{
				if (!running)
				{
					break;
				}
				LauncherLog.Write("Error: UDP bridge " + ex3.Message);
			}
		}
	}

	public void Dispose()
	{
		running = false;
		local.Close();
		remote.Close();
		if (thread.IsAlive)
		{
			thread.Join(1000);
		}
	}
}
