using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace LegacyMP;

internal static class DiagnosticsReport
{
	internal static string Save(LauncherSettings settings, bool hosting)
	{
		string text = Path.Combine(LegacyPaths.DataDirectory, "diagnostics.txt");
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("LegacyMP Diagnostics");
		stringBuilder.AppendLine("Time: " + DateTime.UtcNow.ToString("u"));
		stringBuilder.AppendLine("OS: " + Environment.OSVersion);
		stringBuilder.AppendLine("Game: " + GameInstallation.Version(settings.GamePath));
		stringBuilder.AppendLine("Game files: " + (GameInstallation.IsValid(settings.GamePath) ? "OK" : "Missing"));
		stringBuilder.AppendLine("Host: " + settings.Host);
		stringBuilder.AppendLine("Port: " + settings.Port);
		stringBuilder.AppendLine("Room: " + settings.Room);
		stringBuilder.AppendLine("Relay: " + (hosting ? "Listening" : "Stopped"));
		stringBuilder.AppendLine("Rate: " + settings.NetworkRate);
		stringBuilder.AppendLine("Interpolation: " + settings.InterpolationMs);
		stringBuilder.AppendLine("Extrapolation: " + settings.MaxExtrapolationMs);
		stringBuilder.AppendLine("Timeout: " + settings.ConnectionTimeoutMs);
		try
		{
			string path = Path.Combine(LegacyPaths.UserGameDirectory, "settings\\legacyMP-diagnostics.json");
			Dictionary<string, object> dictionary = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
			if (dictionary != null)
			{
				string[] array = new string[14]
				{
					"version", "protocolVersion", "state", "role", "peers", "rttMs", "jitterMs", "lossPct", "packetsSent", "packetsReceived",
					"bytesSent", "bytesReceived", "lastError", "recentErrors"
				};
				string[] array2 = array;
				foreach (string text2 in array2)
				{
					if (!dictionary.TryGetValue(text2, out var value) || value == null)
					{
						continue;
					}
					if (value is IEnumerable enumerable && !(value is string))
					{
						List<string> list = new List<string>();
						foreach (object item in enumerable)
						{
							list.Add(Convert.ToString(item));
						}
						stringBuilder.AppendLine(text2 + ": " + string.Join(" | ", list.ToArray()));
					}
					else
					{
						stringBuilder.AppendLine(text2 + ": " + Convert.ToString(value));
					}
				}
			}
		}
		catch
		{
		}
		File.WriteAllText(text, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		return text;
	}
}
