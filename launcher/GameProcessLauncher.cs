using System;
using System.Diagnostics;
using System.IO;

namespace LegacyMP;

internal static class GameProcessLauncher
{
	internal static Process Start(string gamePath, string host, int port, string room, string nickname, string password = "", bool createRoom = true, string displayHost = null, int displayPort = 0)
	{
		string fileName = Path.Combine(gamePath, "Bin64\\BeamNG.drive.x64.exe");
		ProcessStartInfo processStartInfo = new ProcessStartInfo(fileName);
		processStartInfo.WorkingDirectory = gamePath;
		processStartInfo.UseShellExecute = false;
		ProcessStartInfo processStartInfo2 = processStartInfo;
		processStartInfo2.EnvironmentVariables["LMP_AUTOCONNECT"] = ((host == null) ? "0" : "1");
		processStartInfo2.EnvironmentVariables["LMP_CREATE"] = (createRoom ? "1" : "0");
		if (host != null)
		{
			processStartInfo2.EnvironmentVariables["LMP_HOST"] = host;
			processStartInfo2.EnvironmentVariables["LMP_DISPLAY_HOST"] = displayHost ?? host;
			processStartInfo2.EnvironmentVariables["LMP_DISPLAY_PORT"] = ((displayPort > 0) ? displayPort : port).ToString();
			processStartInfo2.EnvironmentVariables["LMP_PORT"] = port.ToString();
			processStartInfo2.EnvironmentVariables["LMP_ROOM"] = room;
			processStartInfo2.EnvironmentVariables["LMP_NICK"] = nickname;
			processStartInfo2.EnvironmentVariables["LMP_PASSWORD"] = password ?? "";
		}
		Process process = Process.Start(processStartInfo2);
		if (process == null)
		{
			throw new InvalidOperationException("Game launch failed");
		}
		return process;
	}
}
