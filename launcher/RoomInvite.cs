using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace LegacyMP;

internal static class RoomInvite
{
	internal static string Create(string preferredHost, int port, string room)
	{
		if (!IPAddress.TryParse(preferredHost, out var address) || address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address) || !IsLocal(address))
		{
			List<string> list = LocalAddresses();
			address = ((list.Count > 0) ? IPAddress.Parse(list[0]) : null);
		}
		if (address == null)
		{
			throw new InvalidOperationException("No LAN IPv4");
		}
		return string.Concat(address, ":", port, "/", room);
	}

	internal static List<string> LocalAddresses()
	{
		List<string> list = new List<string>();
		NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
		foreach (NetworkInterface networkInterface in allNetworkInterfaces)
		{
			if (networkInterface.OperationalStatus != OperationalStatus.Up || networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
			{
				continue;
			}
			foreach (UnicastIPAddressInformation unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
			{
				if (unicastAddress.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(unicastAddress.Address))
				{
					list.Add(unicastAddress.Address.ToString());
				}
			}
		}
		return list;
	}

	private static bool IsLocal(IPAddress address)
	{
		NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
		foreach (NetworkInterface networkInterface in allNetworkInterfaces)
		{
			foreach (UnicastIPAddressInformation unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
			{
				if (unicastAddress.Address.Equals(address))
				{
					return true;
				}
			}
		}
		return false;
	}

	internal static bool TryParse(string value, out string host, out int port, out string room)
	{
		host = null;
		port = 0;
		room = null;
		Match match = Regex.Match(value ?? "", "^\\s*(\\d{1,3}(?:\\.\\d{1,3}){3}):(\\d{1,5})/([A-Za-z0-9]{1,16})\\s*$");
		if (!match.Success || !IPAddress.TryParse(match.Groups[1].Value, out var address) || address.AddressFamily != AddressFamily.InterNetwork || !int.TryParse(match.Groups[2].Value, out port) || port < 1 || port > 65535)
		{
			return false;
		}
		host = address.ToString();
		room = match.Groups[3].Value.ToUpperInvariant();
		return true;
	}
}
