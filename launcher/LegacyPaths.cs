using System;
using System.IO;

namespace LegacyMP
{
    internal static class LegacyPaths
    {
        internal static string DataDirectory
        {
            get
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LegacyMP");
                Directory.CreateDirectory(path);
                return path;
            }
        }

        internal static string SettingsFile { get { return Path.Combine(DataDirectory, "settings.json"); } }
        internal static string UserGameDirectory
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BeamNG.drive"); }
        }
    }
}
