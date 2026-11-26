using System;
using System.IO;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

namespace LegacyMP
{
    internal sealed class LauncherSettings
    {
        public string GamePath { get; set; }
        public bool SetupComplete { get; set; }
        public string Nickname { get; set; }
        public string AvatarColorHex { get; set; }
        public string Host { get; set; }
        public string Room { get; set; }
        public string Password { get; set; }
        public int Port { get; set; }
        public int PlayerLimit { get; set; }
        public bool MinimizeToTray { get; set; }
        public string Theme { get; set; }
        public string AccentHex { get; set; }
        public int NetworkRate { get; set; }
        public int InterpolationMs { get; set; }
        public int MaxExtrapolationMs { get; set; }
        public int SnapMeters { get; set; }
        public int SpawnDistanceMeters { get; set; }
        public bool? AutoReconnect { get; set; }
        public int ReconnectIntervalSeconds { get; set; }
        public int ReconnectAttempts { get; set; }
        public int ConnectionTimeoutMs { get; set; }
        public bool? ShowRemoteVehicles { get; set; }
        public bool? ShowPlayerNames { get; set; }
        public int NameplateDistance { get; set; }
        public int RemoteOpacityPercent { get; set; }

        internal static LauncherSettings Load()
        {
            try
            {
                if (File.Exists(LegacyPaths.SettingsFile))
                {
                    var json = new JavaScriptSerializer();
                    var loaded = json.Deserialize<LauncherSettings>(File.ReadAllText(LegacyPaths.SettingsFile));
                    if (loaded != null) return loaded.Normalize();
                }
            }
            catch { }
            return new LauncherSettings().Normalize();
        }

        internal void Save()
        {
            Normalize();
            string temporary = LegacyPaths.SettingsFile + ".tmp";
            File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(this));
            File.Copy(temporary, LegacyPaths.SettingsFile, true);
            File.Delete(temporary);
        }

        internal LauncherSettings Normalize()
        {
            if (string.IsNullOrWhiteSpace(GamePath)) GamePath = GameInstallation.DefaultPath();
            if (string.IsNullOrWhiteSpace(Nickname)) Nickname = Environment.UserName.Length <= 24 ? Environment.UserName : "Player";
            if (string.IsNullOrEmpty(AvatarColorHex) || !Regex.IsMatch(AvatarColorHex, "^#[0-9A-Fa-f]{6}$")) AvatarColorHex = "#E9430A";
            if (string.IsNullOrWhiteSpace(Host)) Host = "127.0.0.1";
            if (string.IsNullOrWhiteSpace(Room)) Room = "LEGACY";
            if (Password == null) Password = "";
            if (Port < 1 || Port > 65535) Port = 27015;
            if (PlayerLimit < 2 || PlayerLimit > 10) PlayerLimit = 10;
            if (NetworkRate < 10 || NetworkRate > 60) NetworkRate = 25;
            if (InterpolationMs < 50 || InterpolationMs > 300) InterpolationMs = 100;
            if (MaxExtrapolationMs < 0 || MaxExtrapolationMs > 500) MaxExtrapolationMs = 100;
            if (SnapMeters < 2 || SnapMeters > 20) SnapMeters = 5;
            if (SpawnDistanceMeters < 4 || SpawnDistanceMeters > 12) SpawnDistanceMeters = 5;
            if (!AutoReconnect.HasValue) AutoReconnect = true;
            if (ReconnectIntervalSeconds < 3 || ReconnectIntervalSeconds > 30) ReconnectIntervalSeconds = 5;
            if (ReconnectAttempts < 1 || ReconnectAttempts > 100) ReconnectAttempts = 8;
            if (ConnectionTimeoutMs < 3000 || ConnectionTimeoutMs > 30000) ConnectionTimeoutMs = 10000;
            if (!ShowRemoteVehicles.HasValue) ShowRemoteVehicles = true;
            if (!ShowPlayerNames.HasValue) ShowPlayerNames = true;
            if (NameplateDistance < 20 || NameplateDistance > 500) NameplateDistance = 100;
            if (RemoteOpacityPercent < 20 || RemoteOpacityPercent > 100) RemoteOpacityPercent = 100;
            if (Theme == "AMOLED") Theme = "Dark";
            if (Theme != "Dark") Theme = "Light";
            if (string.IsNullOrEmpty(AccentHex) || !Regex.IsMatch(AccentHex, "^#[0-9A-Fa-f]{6}$")) AccentHex = "#E9430A";
            return this;
        }
    }
}
