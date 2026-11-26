using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Web.Script.Serialization;

namespace LegacyMP
{
    internal static class ConnectionProbe
    {
        internal static string Run(string host, int port, string room, string nickname, string password)
        {
            var json = new JavaScriptSerializer();
            using (var udp = new UdpClient())
            {
                udp.Client.ReceiveTimeout = 2000;
                udp.Connect(host, port);
                byte[] hello = Encoding.UTF8.GetBytes(json.Serialize(new {
                    type = "HELLO", version = 1, room = room, nickname = nickname,
                    password = password, player_limit = 10
                }));
                udp.Send(hello, hello.Length);
                IPEndPoint source = null;
                byte[] response = udp.Receive(ref source);
                var packet = json.DeserializeObject(Encoding.UTF8.GetString(response)) as Dictionary<string, object>;
                if (packet == null || !packet.ContainsKey("type")) return "Error: invalid response";
                string kind = Convert.ToString(packet["type"]);
                if (kind == "ERROR")
                    return "Error: " + Convert.ToString(packet.ContainsKey("message") ? packet["message"] : "server");
                if (kind != "WELCOME") return "Error: unexpected response";
                try
                {
                    if (!packet.ContainsKey("version") || Convert.ToInt32(packet["version"]) != 1)
                        return "Error: protocol version";
                }
                catch { return "Error: protocol version"; }
                byte[] leave = Encoding.UTF8.GetBytes("{\"type\":\"LEAVE\"}");
                udp.Send(leave, leave.Length);
                return "Connected";
            }
        }
    }
}
