using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace LegacyMP;

internal static class GameInstallation
{
	internal static string DefaultPath()
	{
		string text = "C:\\Program1\\BeamNG.drive";
		if (IsValid(text))
		{
			return text;
		}
		string text2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BeamNG.drive");
		if (!IsValid(text2))
		{
			return "";
		}
		return text2;
	}

	internal static string[] FindCommonInstallations()
	{
		List<string> list = new List<string>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string[] array = new string[8] { "C:\\Program1", "C:\\Program Files", "C:\\Program Files (x86)", "C:\\Games", "D:\\Games", "D:\\SteamLibrary", "E:\\Games", "E:\\SteamLibrary" };
		string[] array2 = new string[2] { "BeamNG.drive", "steamapps\\common\\BeamNG.drive" };
		string[] array3 = array;
		foreach (string path in array3)
		{
			string[] array4 = array2;
			foreach (string path2 in array4)
			{
				string text = Path.Combine(path, path2);
				if (hashSet.Add(text) && IsValid(text))
				{
					list.Add(text);
				}
			}
		}
		return list.ToArray();
	}

	internal static bool IsValid(string path)
	{
		if (!string.IsNullOrWhiteSpace(path) && File.Exists(Path.Combine(path, "Bin64\\BeamNG.drive.x64.exe")))
		{
			return File.Exists(Path.Combine(path, "lua\\ge\\main.lua"));
		}
		return false;
	}

	internal static string Version(string path)
	{
		try
		{
			string text = Path.Combine(path ?? "", "Bin64\\BeamNG.drive.x64.exe");
			return File.Exists(text) ? FileVersionInfo.GetVersionInfo(text).ProductVersion : "Not found";
		}
		catch
		{
			return "Unknown";
		}
	}
}
