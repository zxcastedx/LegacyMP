using System;
using System.IO;
using System.Text;

namespace LegacyMP;

internal static class LauncherLog
{
	private static readonly object Gate = new object();

	internal static void Write(string line)
	{
		try
		{
			string path = Path.Combine(LegacyPaths.DataDirectory, "launcher.log");
			string s = DateTime.UtcNow.ToString("u") + " " + line + Environment.NewLine;
			byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(s);
			lock (Gate)
			{
				using FileStream fileStream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
				fileStream.Write(bytes, 0, bytes.Length);
				fileStream.Flush(flushToDisk: true);
			}
		}
		catch
		{
		}
	}
}
