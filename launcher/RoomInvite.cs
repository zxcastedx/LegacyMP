using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace LegacyMP
{
    internal static class RoomInvite
    {
        internal static string Create(string preferredHost, int port, string room)
        {
            IPAddress address;
            if (!IPAddress.TryParse(preferredHost, out address) ||
                address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address) ||
                !IsLocal(address))
            {
                var options = LocalAddresses();
                address = options.Count > 0 ? IPAddress.Parse(options[0]) : null;
            }
            if (address == null) throw new InvalidOperationException("No LAN IPv4");
            return address + ":" + port + "/" + room;
        }

        internal static List<string> LocalAddresses()
        {
            var result = new List<string>();
            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (UnicastIPAddressInformation item in adapter.GetIPProperties().UnicastAddresses)
                    if (item.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(item.Address)) result.Add(item.Address.ToString());
            }
            return result;
        }

        private static bool IsLocal(IPAddress address)
        {
            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                foreach (UnicastIPAddressInformation item in adapter.GetIPProperties().UnicastAddresses)
                    if (item.Address.Equals(address)) return true;
            return false;
        }

        internal static bool TryParse(string value, out string host, out int port, out string room)
        {
            host = null; port = 0; room = null;
            Match match = Regex.Match(value ?? "", @"^\s*(\d{1,3}(?:\.\d{1,3}){3}):(\d{1,5})/([A-Za-z0-9]{1,16})\s*$");
            IPAddress address;
            if (!match.Success || !IPAddress.TryParse(match.Groups[1].Value, out address) ||
                address.AddressFamily != AddressFamily.InterNetwork ||
                !int.TryParse(match.Groups[2].Value, out port) || port < 1 || port > 65535)
                return false;
            host = address.ToString();
            room = match.Groups[3].Value.ToUpperInvariant();
            return true;
        }
    }
}
