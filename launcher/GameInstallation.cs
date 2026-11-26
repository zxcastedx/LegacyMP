using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;

namespace LegacyMP
{
    internal static class GameInstallation
    {
        internal static string DefaultPath()
        {
            string first = @"C:\Program1\BeamNG.drive";
            if (IsValid(first)) return first;
            string second = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "BeamNG.drive");
            return IsValid(second) ? second : "";
        }

        internal static string[] FindCommonInstallations()
        {
            var found = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] roots = { @"C:\Program1", @"C:\Program Files", @"C:\Program Files (x86)",
                @"C:\Games", @"D:\Games", @"D:\SteamLibrary", @"E:\Games", @"E:\SteamLibrary" };
            string[] suffixes = { "BeamNG.drive", @"steamapps\common\BeamNG.drive" };
            foreach (string root in roots)
                foreach (string suffix in suffixes)
                {
                    string candidate = Path.Combine(root, suffix);
                    if (seen.Add(candidate) && IsValid(candidate)) found.Add(candidate);
                }
            return found.ToArray();
        }

        internal static bool IsValid(string path)
        {
            return !string.IsNullOrWhiteSpace(path) &&
                File.Exists(Path.Combine(path, @"Bin64\BeamNG.drive.x64.exe")) &&
                File.Exists(Path.Combine(path, @"lua\ge\main.lua"));
        }

        internal static string Version(string path)
        {
            try
            {
                string exe = Path.Combine(path ?? "", @"Bin64\BeamNG.drive.x64.exe");
                return File.Exists(exe) ? FileVersionInfo.GetVersionInfo(exe).ProductVersion : "Not found";
            }
            catch { return "Unknown"; }
        }
    }
}
