using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace LegacyMP
{
    internal static class DiagnosticsReport
    {
        internal static string Save(LauncherSettings settings, bool hosting)
        {
            string path = Path.Combine(LegacyPaths.DataDirectory, "diagnostics.txt");
            var text = new StringBuilder();
            text.AppendLine("LegacyMP Diagnostics");
            text.AppendLine("Time: " + DateTime.UtcNow.ToString("u"));
            text.AppendLine("OS: " + Environment.OSVersion);
            text.AppendLine("Game: " + GameInstallation.Version(settings.GamePath));
            text.AppendLine("Game files: " + (GameInstallation.IsValid(settings.GamePath) ? "OK" : "Missing"));
            text.AppendLine("Host: " + settings.Host);
            text.AppendLine("Port: " + settings.Port);
            text.AppendLine("Room: " + settings.Room);
            text.AppendLine("Relay: " + (hosting ? "Listening" : "Stopped"));
            text.AppendLine("Rate: " + settings.NetworkRate);
            text.AppendLine("Interpolation: " + settings.InterpolationMs);
            text.AppendLine("Extrapolation: " + settings.MaxExtrapolationMs);
            text.AppendLine("Timeout: " + settings.ConnectionTimeoutMs);
            try
            {
                string snapshot = Path.Combine(LegacyPaths.UserGameDirectory, @"settings\legacyMP-diagnostics.json");
                var values = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(snapshot));
                if (values != null)
                {
                    string[] fields = { "version", "protocolVersion", "state", "role", "peers",
                        "rttMs", "jitterMs", "lossPct", "packetsSent", "packetsReceived",
                        "bytesSent", "bytesReceived", "lastError", "recentErrors" };
                    foreach (string field in fields)
                    {
                        object value;
                        if (values.TryGetValue(field, out value) && value != null)
                        {
                            var errors = value as System.Collections.IEnumerable;
                            if (errors != null && !(value is string))
                            {
                                var parts = new List<string>();
                                foreach (object error in errors) parts.Add(Convert.ToString(error));
                                text.AppendLine(field + ": " + string.Join(" | ", parts.ToArray()));
                            }
                            else text.AppendLine(field + ": " + Convert.ToString(value));
                        }
                    }
                }
            }
            catch { }
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
            return path;
        }
    }
}
