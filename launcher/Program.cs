using System;
using System.Threading;
using System.Windows.Forms;

namespace LegacyMP;

internal static class Program
{
	[STAThread]
	private static void Main(string[] args)
	{
		if (args.Length > 0 && args[0] == "--server")
		{
			int port = ((args.Length > 1) ? int.Parse(args[1]) : 27015);
			using RelayServer relayServer = new RelayServer((string line) =>
			{
				Console.WriteLine(line);
			});
			relayServer.Start(port);
			Thread.Sleep(-1);
			return;
		}
		if (args.Length > 0 && args[0] == "--install-only")
		{
			Installer.Install((args.Length > 1) ? args[1] : GameInstallation.DefaultPath());
			return;
		}
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(defaultValue: false);
		Application.ThreadException += (object sender, ThreadExceptionEventArgs e) =>
		{
			LauncherLog.Write("Error: " + e.Exception);
			MessageBox.Show("Error: " + e.Exception.Message, "LegacyMP");
		};
		AppDomain.CurrentDomain.UnhandledException += (object sender, UnhandledExceptionEventArgs e) =>
		{
			LauncherLog.Write("Fatal: " + e.ExceptionObject);
		};
		LauncherSettings launcherSettings = LauncherSettings.Load();
		if (!launcherSettings.SetupComplete)
		{
			using SetupForm setupForm = new SetupForm(launcherSettings);
			if (setupForm.ShowDialog() != DialogResult.OK)
			{
				return;
			}
		}
		Application.Run(new MainForm());
	}
}
