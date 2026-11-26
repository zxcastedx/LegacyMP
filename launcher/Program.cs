using System;
using System.Threading;
using System.Windows.Forms;

namespace LegacyMP
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--server")
            {
                int port = args.Length > 1 ? int.Parse(args[1]) : 27015;
                using (var server = new RelayServer(delegate(string line) { Console.WriteLine(line); }))
                {
                    server.Start(port);
                    Thread.Sleep(Timeout.Infinite);
                }
                return;
            }
            if (args.Length > 0 && args[0] == "--install-only")
            {
                Installer.Install(args.Length > 1 ? args[1] : GameInstallation.DefaultPath());
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                LauncherLog.Write("Error: " + e.Exception);
                MessageBox.Show("Error: " + e.Exception.Message, "LegacyMP");
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                LauncherLog.Write("Fatal: " + e.ExceptionObject);
            };
            var settings = LauncherSettings.Load();
            if (!settings.SetupComplete)
            {
                using (var setup = new SetupForm(settings))
                    if (setup.ShowDialog() != DialogResult.OK) return;
            }
            Application.Run(new MainForm());
        }
    }
}
