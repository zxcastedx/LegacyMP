using System;
using System.Diagnostics;
using System.IO;

namespace LegacyMP
{
    internal static class GameProcessLauncher
    {
        internal static Process Start(string gamePath, string host, int port, string room, string nickname,
            string password = "", bool createRoom = true)
        {
            string exe = Path.Combine(gamePath, @"Bin64\BeamNG.drive.x64.exe");
            var info = new ProcessStartInfo(exe) { WorkingDirectory = gamePath, UseShellExecute = false };
            info.EnvironmentVariables["LMP_AUTOCONNECT"] = host == null ? "0" : "1";
            info.EnvironmentVariables["LMP_CREATE"] = createRoom ? "1" : "0";
            if (host != null)
            {
                info.EnvironmentVariables["LMP_HOST"] = host;
                info.EnvironmentVariables["LMP_PORT"] = port.ToString();
                info.EnvironmentVariables["LMP_ROOM"] = room;
                info.EnvironmentVariables["LMP_NICK"] = nickname;
                info.EnvironmentVariables["LMP_PASSWORD"] = password ?? "";
            }
            Process process = Process.Start(info);
            if (process == null) throw new InvalidOperationException("Game launch failed");
            return process;
        }
    }
}
