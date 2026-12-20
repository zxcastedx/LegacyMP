using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Web.Script.Serialization;

namespace LegacyMP;

internal static class ConnectionProbe
{
	internal static string Run(string host, int port, string room, string nickname, string password)
	{
		JavaScriptSerializer javaScriptSerializer = new JavaScriptSerializer();
		using UdpClient udpClient = new UdpClient();
		udpClient.Client.ReceiveTimeout = 2000;
		udpClient.Connect(host, port);
		byte[] bytes = Encoding.UTF8.GetBytes(javaScriptSerializer.Serialize(new
		{
			type = "HELLO",
			version = 1,
			room = room,
			nickname = nickname,
			password = password,
			player_limit = 10,
			create = false
		}));
		udpClient.Send(bytes, bytes.Length);
		IPEndPoint remoteEP = null;
		byte[] bytes2 = udpClient.Receive(ref remoteEP);
		if (!(javaScriptSerializer.DeserializeObject(Encoding.UTF8.GetString(bytes2)) is Dictionary<string, object> dictionary) || !dictionary.ContainsKey("type"))
		{
			return "Error: invalid response";
		}
		string text = Convert.ToString(dictionary["type"]);
		if (text == "ERROR")
		{
			return "Error: " + Convert.ToString(dictionary.ContainsKey("message") ? dictionary["message"] : "server");
		}
		if (text != "WELCOME")
		{
			return "Error: unexpected response";
		}
		try
		{
			if (!dictionary.ContainsKey("version") || Convert.ToInt32(dictionary["version"]) != 1)
			{
				return "Error: protocol version";
			}
		}
		catch
		{
			return "Error: protocol version";
		}
		byte[] bytes3 = Encoding.UTF8.GetBytes("{\"type\":\"LEAVE\"}");
		udpClient.Send(bytes3, bytes3.Length);
		return "Connected";
	}
}
