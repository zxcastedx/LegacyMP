using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LegacyMP
{
    internal static class Installer
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        private static void Deploy(string resource, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (source == null) throw new InvalidOperationException("Error: missing resource");
                using (var output = new FileStream(path, FileMode.Create, FileAccess.Write)) source.CopyTo(output);
            }
        }

        private static void AtomicText(string path, string content)
        {
            string temporary = path + ".lmp-tmp";
            File.WriteAllText(temporary, content, Utf8);
            File.Copy(temporary, path, true);
            File.Delete(temporary);
        }

        private static void PatchMain(string path)
        {
            string current = File.ReadAllText(path, Utf8);
            if (!current.Contains("function loadGameModeModules(") || !current.Contains("function init()"))
                throw new InvalidOperationException("Error: unsupported game version");
            string backup = path + ".legacymp-original.bak";
            if (!File.Exists(backup)) File.Copy(path, backup);
            string newline = current.Contains("\r\n") ? "\r\n" : "\n";
            current = Regex.Replace(current, @"(?m)^[ \t]*extensions\.load\(['\"" ]?(?:btNetwork|btGameplay)['\"" ]?\)[ \t]*\r?\n", "");
            const string modeAnchor = "  extensions.load(sharedModules, extraUserRequestedExtensions, ...)";
            int modeIndex = current.IndexOf(modeAnchor, StringComparison.Ordinal);
            int initStart = current.IndexOf("function init()", StringComparison.Ordinal);
            int initIndex = current.IndexOf("  extensions.load(coreModules)", initStart, StringComparison.Ordinal);
            if (modeIndex < 0 || initIndex < 0) throw new InvalidOperationException("Error: game startup hook");
            string loads = newline + "  extensions.load('btNetwork')" + newline + "  extensions.load('btGameplay')";
            current = current.Insert(initIndex + "  extensions.load(coreModules)".Length, loads);
            current = current.Insert(modeIndex + modeAnchor.Length, loads);
            AtomicText(path, current);
        }

        internal static void Install(string game)
        {
            if (!GameInstallation.IsValid(game)) throw new InvalidOperationException("Error: game not found");
            Deploy("LMP.NetworkLua", Path.Combine(game, @"lua\ge\extensions\btNetwork.lua"));
            Deploy("LMP.GameplayLua", Path.Combine(game, @"lua\ge\extensions\btGameplay.lua"));
            Deploy("LMP.RemoteLua", Path.Combine(game, @"lua\ge\extensions\btRemoteVehicles.lua"));
            Deploy("LMP.RemotePhysicsLua", Path.Combine(game, @"lua\ge\extensions\btRemotePhysics.lua"));
            Deploy("LMP.TrafficLua", Path.Combine(game, @"lua\ge\extensions\btTraffic.lua"));
            Deploy("LMP.DamageLua", Path.Combine(game, @"lua\ge\extensions\btDamage.lua"));
            Deploy("LMP.StatisticsLua", Path.Combine(game, @"lua\ge\extensions\btStatistics.lua"));
            Deploy("LMP.SessionActionsLua", Path.Combine(game, @"lua\ge\extensions\btSessionActions.lua"));
            Deploy("LMP.NameplatesLua", Path.Combine(game, @"lua\ge\extensions\btNameplates.lua"));
            Deploy("LMP.SessionStoreLua", Path.Combine(game, @"lua\ge\extensions\btSessionStore.lua"));
            Deploy("LMP.DiagnosticsLua", Path.Combine(game, @"lua\ge\extensions\btDiagnostics.lua"));
            string app = Path.Combine(game, @"ui\modules\apps\LegacyMP");
            Deploy("LMP.AppJson", Path.Combine(app, "app.json"));
            Deploy("LMP.AppJs", Path.Combine(app, "app.js"));
            Deploy("LMP.AppHtml", Path.Combine(app, "app.html"));
            string networkApp = Path.Combine(game, @"ui\modules\apps\LegacyMPNet");
            Deploy("LMP.NetAppJson", Path.Combine(networkApp, "app.json"));
            Deploy("LMP.NetAppJs", Path.Combine(networkApp, "app.js"));
            Deploy("LMP.NetAppHtml", Path.Combine(networkApp, "app.html"));
            PatchMain(Path.Combine(game, @"lua\ge\main.lua"));
        }

        internal static void WriteConfig(string host, int port, string room, string nickname, int playerLimit, LauncherSettings settings)
        {
            string directory = Path.Combine(LegacyPaths.UserGameDirectory, "settings");
            Directory.CreateDirectory(directory);
            AtomicText(Path.Combine(directory, "legacyMP.json"), new JavaScriptSerializer().Serialize(new {
                host = host, port = port, room = room, nickname = nickname,
                password = settings.Password, playerLimit = playerLimit, autoConnect = true,
                networkRate = settings.NetworkRate, interpolationMs = settings.InterpolationMs,
                maxExtrapolationMs = settings.MaxExtrapolationMs, snapMeters = settings.SnapMeters,
                spawnDistanceMeters = settings.SpawnDistanceMeters,
                autoReconnect = settings.AutoReconnect == true,
                reconnectIntervalSeconds = settings.ReconnectIntervalSeconds,
                reconnectAttempts = settings.ReconnectAttempts,
                connectionTimeoutMs = settings.ConnectionTimeoutMs,
                showRemoteVehicles = settings.ShowRemoteVehicles == true
                ,showPlayerNames = settings.ShowPlayerNames == true,
                nameplateDistance = settings.NameplateDistance,
                remoteOpacityPercent = settings.RemoteOpacityPercent,
                uiTheme = settings.Theme,
                accentHex = settings.AccentHex
            }));
        }
    }
}
