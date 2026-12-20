using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LegacyMP;

internal static class Installer
{
	private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

	private static void Deploy(string resource, string path)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource);
		if (stream == null)
		{
			throw new InvalidOperationException("Error: missing resource");
		}
		using FileStream destination = new FileStream(path, FileMode.Create, FileAccess.Write);
		stream.CopyTo(destination);
	}

	private static void AtomicText(string path, string content)
	{
		string text = path + ".lmp-tmp";
		File.WriteAllText(text, content, Utf8);
		File.Copy(text, path, overwrite: true);
		File.Delete(text);
	}

	private static void PatchMain(string path)
	{
		string text = File.ReadAllText(path, Utf8);
		if (!text.Contains("function loadGameModeModules(") || !text.Contains("function init()"))
		{
			throw new InvalidOperationException("Error: unsupported game version");
		}
		string text2 = path + ".legacymp-original.bak";
		if (!File.Exists(text2))
		{
			File.Copy(path, text2);
		}
		string text3 = (text.Contains("\r\n") ? "\r\n" : "\n");
		text = Regex.Replace(text, "(?m)^[ \\t]*extensions\\.load\\(['\\\" ]?(?:btNetwork|btGameplay)['\\\" ]?\\)[ \\t]*\\r?\\n", "");
		int num = text.IndexOf("  extensions.load(sharedModules, extraUserRequestedExtensions, ...)", StringComparison.Ordinal);
		int startIndex = text.IndexOf("function init()", StringComparison.Ordinal);
		int num2 = text.IndexOf("  extensions.load(coreModules)", startIndex, StringComparison.Ordinal);
		if (num < 0 || num2 < 0)
		{
			throw new InvalidOperationException("Error: game startup hook");
		}
		string value = text3 + "  extensions.load('btNetwork')" + text3 + "  extensions.load('btGameplay')";
		text = text.Insert(num2 + "  extensions.load(coreModules)".Length, value);
		text = text.Insert(num + "  extensions.load(sharedModules, extraUserRequestedExtensions, ...)".Length, value);
		AtomicText(path, text);
	}

	internal static void Install(string game)
	{
		if (!GameInstallation.IsValid(game))
		{
			throw new InvalidOperationException("Error: game not found");
		}
		Deploy("LMP.NetworkLua", Path.Combine(game, "lua\\ge\\extensions\\btNetwork.lua"));
		Deploy("LMP.GameplayLua", Path.Combine(game, "lua\\ge\\extensions\\btGameplay.lua"));
		Deploy("LMP.RemoteLua", Path.Combine(game, "lua\\ge\\extensions\\btRemoteVehicles.lua"));
		Deploy("LMP.RemotePhysicsLua", Path.Combine(game, "lua\\ge\\extensions\\btRemotePhysics.lua"));
		Deploy("LMP.TrafficLua", Path.Combine(game, "lua\\ge\\extensions\\btTraffic.lua"));
		Deploy("LMP.DamageLua", Path.Combine(game, "lua\\ge\\extensions\\btDamage.lua"));
		Deploy("LMP.StatisticsLua", Path.Combine(game, "lua\\ge\\extensions\\btStatistics.lua"));
		Deploy("LMP.SessionActionsLua", Path.Combine(game, "lua\\ge\\extensions\\btSessionActions.lua"));
		Deploy("LMP.NameplatesLua", Path.Combine(game, "lua\\ge\\extensions\\btNameplates.lua"));
		Deploy("LMP.SessionStoreLua", Path.Combine(game, "lua\\ge\\extensions\\btSessionStore.lua"));
		Deploy("LMP.DiagnosticsLua", Path.Combine(game, "lua\\ge\\extensions\\btDiagnostics.lua"));
		string path = Path.Combine(game, "ui\\modules\\apps\\LegacyMP");
		Deploy("LMP.AppJson", Path.Combine(path, "app.json"));
		Deploy("LMP.AppJs", Path.Combine(path, "app.js"));
		Deploy("LMP.AppHtml", Path.Combine(path, "app.html"));
		string path2 = Path.Combine(game, "ui\\modules\\apps\\LegacyMPNet");
		Deploy("LMP.NetAppJson", Path.Combine(path2, "app.json"));
		Deploy("LMP.NetAppJs", Path.Combine(path2, "app.js"));
		Deploy("LMP.NetAppHtml", Path.Combine(path2, "app.html"));
		PatchMain(Path.Combine(game, "lua\\ge\\main.lua"));
	}

	internal static void WriteConfig(string host, int port, string room, string nickname, int playerLimit, LauncherSettings settings, string displayHost = null, int displayPort = 0)
	{
		string text = Path.Combine(LegacyPaths.UserGameDirectory, "settings");
		Directory.CreateDirectory(text);
		AtomicText(Path.Combine(text, "legacyMP.json"), new JavaScriptSerializer().Serialize(new
		{
			host = host,
			displayHost = (displayHost ?? host),
			port = port,
			displayPort = ((displayPort > 0) ? displayPort : port),
			room = room,
			nickname = nickname,
			password = settings.Password,
			playerLimit = playerLimit,
			autoConnect = true,
			networkRate = settings.NetworkRate,
			interpolationMs = settings.InterpolationMs,
			maxExtrapolationMs = settings.MaxExtrapolationMs,
			snapMeters = settings.SnapMeters,
			spawnDistanceMeters = settings.SpawnDistanceMeters,
			autoReconnect = (settings.AutoReconnect == true),
			reconnectIntervalSeconds = settings.ReconnectIntervalSeconds,
			reconnectAttempts = settings.ReconnectAttempts,
			connectionTimeoutMs = settings.ConnectionTimeoutMs,
			showRemoteVehicles = (settings.ShowRemoteVehicles == true),
			showPlayerNames = (settings.ShowPlayerNames == true),
			nameplateDistance = settings.NameplateDistance,
			remoteOpacityPercent = settings.RemoteOpacityPercent,
			uiTheme = settings.Theme,
			accentHex = settings.AccentHex
		}));
	}
}
