using System;
using System.IO;
using System.Text;

namespace LegacyMP
{
    internal static class LauncherLog
    {
        private static readonly object Gate = new object();

        internal static void Write(string line)
        {
            try
            {
                string path = Path.Combine(LegacyPaths.DataDirectory, "launcher.log");
                string entry = DateTime.UtcNow.ToString("u") + " " + line + Environment.NewLine;
                byte[] bytes = new UTF8Encoding(false).GetBytes(entry);
                lock (Gate)
                using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
            }
            catch { }
        }
    }
}
