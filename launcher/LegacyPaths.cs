using System;
using System.IO;

namespace LegacyMP;

internal static class LegacyPaths
{
	internal static string DataDirectory
	{
		get
		{
			string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LegacyMP");
			Directory.CreateDirectory(text);
			return text;
		}
	}

	internal static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

	internal static string UserGameDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "BeamNG.drive");
}
