using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace LegacyMP
{
    internal sealed class MainForm : Form
    {
        private readonly LauncherSettings settings;
        private readonly RelayServer server;
        private readonly NotifyIcon tray;
        private readonly TextBox gamePath = new TextBox();
        private readonly TextBox nickname = new TextBox();
        private readonly TextBox host = new TextBox();
        private readonly TextBox invite = new TextBox();
        private readonly TextBox port = new TextBox();
        private readonly TextBox room = new TextBox();
        private readonly TextBox password = new TextBox();
        private readonly TextBox playerLimit = new TextBox();
        private readonly ToolStripStatusLabel status = new ToolStripStatusLabel("Ready");
        private bool exitRequested;

        internal MainForm()
        {
            settings = LauncherSettings.Load();
            server = new RelayServer(SetStatus);
            Text = "LegacyMP";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(480, 458);

            var game = new ThemeGroupBox { Text = "BeamNG.drive 0.14", Location = new Point(12, 10), Size = new Size(456, 72) };
            gamePath.Location = new Point(12, 27);
            gamePath.Size = new Size(340, 24);
            gamePath.ReadOnly = true;
            gamePath.TabStop = false;
            var settingsButton = new Button { Text = "Settings...", Location = new Point(360, 25), Size = new Size(84, 27) };
            settingsButton.Click += delegate { ShowSettings(); };
            game.Controls.Add(gamePath);
            game.Controls.Add(settingsButton);
            Controls.Add(game);

            var singleplayerPage = new Panel { Location = new Point(12, 130), Size = new Size(456, 298) };
            var singleplayer = new Button { Text = "Play BeamNG.drive", Location = new Point(12, 42), Size = new Size(432, 34), Tag = "primary" };
            singleplayer.Click += delegate { LaunchSingleplayer(); };
            singleplayerPage.Controls.Add(singleplayer);
            singleplayerPage.Controls.Add(new Label { Text = "Singleplayer", Location = new Point(12, 13), Size = new Size(250, 21) });
            Controls.Add(singleplayerPage);

            var multiplayerPage = new Panel { Location = new Point(12, 130), Size = new Size(456, 298), Visible = false };

            var multiplayer = new ThemeGroupBox { Text = "Room", Location = new Point(0, 0), Size = new Size(456, 250) };
            AddField(multiplayer, "Nickname", nickname, 26, 288);
            AddField(multiplayer, "Invite", invite, 55, 257);
            var paste = new Button { Text = "Paste", Location = new Point(365, 54), Size = new Size(70, 27) };
            paste.Click += delegate {
                if (!Clipboard.ContainsText()) return;
                invite.Text = Clipboard.GetText().Trim();
                SetStatus(ReadInvite() ? "Invite applied" : "Error: invalid invite");
            };
            multiplayer.Controls.Add(paste);
            AddField(multiplayer, "Host IPv4", host, 84, 288);
            AddField(multiplayer, "Port", port, 113, 110);
            AddField(multiplayer, "Room", room, 142, 180);
            var generate = new Button { Text = "New", Location = new Point(289, 141), Size = new Size(70, 27) };
            generate.Click += delegate { room.Text = "LMP" + Guid.NewGuid().ToString("N").Substring(0, 7).ToUpperInvariant(); };
            var copy = new Button { Text = "Copy", Location = new Point(365, 141), Size = new Size(70, 27) };
            copy.Click += delegate {
                int selectedPort;
                string code = room.Text.Trim().ToUpperInvariant();
                if (!int.TryParse(port.Text, out selectedPort) || selectedPort < 1 || selectedPort > 65535 ||
                    !Regex.IsMatch(code, "^[A-Z0-9]{1,16}$")) { SetStatus("Error: invite fields"); return; }
                Action<string> copyAddress = delegate(string address) {
                    invite.Text = RoomInvite.Create(address, selectedPort, code);
                    Clipboard.SetText(invite.Text);
                    SetStatus("Invite copied");
                };
                try {
                    IPAddress selected;
                    if (IPAddress.TryParse(host.Text.Trim(), out selected) && !IPAddress.IsLoopback(selected) &&
                        RoomInvite.LocalAddresses().Contains(selected.ToString())) { copyAddress(selected.ToString()); return; }
                    var addresses = RoomInvite.LocalAddresses();
                    if (addresses.Count == 0) throw new InvalidOperationException("No LAN IPv4");
                    if (addresses.Count == 1) { copyAddress(addresses[0]); return; }
                    var menu = new ContextMenuStrip();
                    foreach (string address in addresses)
                    {
                        string choice = address;
                        menu.Items.Add(choice, null, delegate { copyAddress(choice); menu.Dispose(); });
                    }
                    menu.Show(copy, new Point(0, copy.Height));
                    SetStatus("Select IPv4");
                }
                catch (Exception ex) { SetStatus("Error: " + ex.Message); }
            };
            multiplayer.Controls.Add(generate);
            multiplayer.Controls.Add(copy);
            AddField(multiplayer, "Password", password, 171, 180);
            password.UseSystemPasswordChar = true;
            multiplayer.Controls.Add(new Label { Text = "Players", Location = new Point(289, 174), Size = new Size(54, 20), TextAlign = ContentAlignment.MiddleLeft });
            playerLimit.Location = new Point(352, 171);
            playerLimit.Size = new Size(72, 24);
            playerLimit.MouseWheel += delegate(object sender, MouseEventArgs e)
            {
                int value;
                if (!int.TryParse(playerLimit.Text, out value)) value = 2;
                playerLimit.Text = Math.Max(2, Math.Min(10, value + Math.Sign(e.Delta))).ToString();
                playerLimit.SelectAll();
            };
            playerLimit.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down) return;
                int value;
                if (!int.TryParse(playerLimit.Text, out value)) value = 2;
                playerLimit.Text = Math.Max(2, Math.Min(10, value + (e.KeyCode == Keys.Up ? 1 : -1))).ToString();
                playerLimit.SelectAll();
                e.Handled = true;
                e.SuppressKeyPress = true;
            };
            multiplayer.Controls.Add(playerLimit);
            var create = new Button { Text = "Host", Location = new Point(12, 207), Size = new Size(211, 31), Tag = "primary" };
            var join = new Button { Text = "Connect", Location = new Point(233, 207), Size = new Size(211, 31) };
            create.Click += delegate { LaunchMultiplayer(true); };
            join.Click += delegate { LaunchMultiplayer(false); };
            multiplayer.Controls.Add(create);
            multiplayer.Controls.Add(join);
            multiplayerPage.Controls.Add(multiplayer);

            var localTest = new Button { Text = "Local test", Location = new Point(0, 260), Size = new Size(222, 30) };
            localTest.Click += delegate { LaunchLocalTest(); };
            multiplayerPage.Controls.Add(localTest);
            var connectionTest = new Button { Text = "Connection test", Location = new Point(230, 260), Size = new Size(226, 30) };
            connectionTest.Click += delegate { ProbeConnection(); };
            multiplayerPage.Controls.Add(connectionTest);
            Controls.Add(multiplayerPage);

            var aboutPage = AboutView.Create();
            aboutPage.Visible = false;
            Controls.Add(aboutPage);
            var playTab = new Button { Text = "Play", Location = new Point(12, 91), Size = new Size(146, 30), Tag = "primary" };
            var multiplayerTab = new Button { Text = "Multiplayer", Location = new Point(167, 91), Size = new Size(146, 30) };
            var aboutTab = new Button { Text = "About", Location = new Point(322, 91), Size = new Size(146, 30) };
            Action<Panel, Button> selectPage = delegate(Panel page, Button active) {
                ClientSize = new Size(480, page == aboutPage ? 535 : 458);
                singleplayerPage.Visible = page == singleplayerPage;
                multiplayerPage.Visible = page == multiplayerPage;
                aboutPage.Visible = page == aboutPage;
                playTab.Tag = active == playTab ? "primary" : null;
                multiplayerTab.Tag = active == multiplayerTab ? "primary" : null;
                aboutTab.Tag = active == aboutTab ? "primary" : null;
                LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
            };
            playTab.Click += delegate { selectPage(singleplayerPage, playTab); };
            multiplayerTab.Click += delegate { selectPage(multiplayerPage, multiplayerTab); };
            aboutTab.Click += delegate { selectPage(aboutPage, aboutTab); };
            Controls.Add(playTab); Controls.Add(multiplayerTab); Controls.Add(aboutTab);

            var statusStrip = new StatusStrip { SizingGrip = false };
            statusStrip.Items.Add(status);
            Controls.Add(statusStrip);

            var trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Open", null, delegate { RestoreWindow(); });
            trayMenu.Items.Add("Profile", null, delegate {
                using (var profile = new ProfileForm(settings)) profile.ShowDialog(this);
            });
            trayMenu.Items.Add("Changelog", null, delegate {
                using (var changelog = new ChangelogForm(settings)) changelog.ShowDialog(this);
            });
            trayMenu.Items.Add("Diagnostics", null, delegate {
                try { SetStatus("Report: " + DiagnosticsReport.Save(settings, server.Running)); }
                catch (Exception ex) { SetStatus("Error: " + ex.Message); }
            });
            trayMenu.Items.Add("About", null, delegate { RestoreWindow(); aboutTab.PerformClick(); });
            trayMenu.Items.Add("Exit", null, delegate { exitRequested = true; Close(); });
            statusStrip.ContextMenuStrip = trayMenu;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray = new NotifyIcon { Icon = Icon, Text = "LegacyMP", ContextMenuStrip = trayMenu };
            tray.DoubleClick += delegate { RestoreWindow(); };
            LoadFields();
            LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
        }

        private static void AddField(Control parent, string caption, TextBox field, int top, int width)
        {
            parent.Controls.Add(new Label { Text = caption, Location = new Point(12, top + 3), Size = new Size(86, 20), TextAlign = ContentAlignment.MiddleLeft });
            field.Location = new Point(101, top);
            field.Size = new Size(width, 24);
            parent.Controls.Add(field);
        }

        private void LoadFields()
        {
            gamePath.Text = settings.GamePath;
            nickname.Text = settings.Nickname;
            host.Text = settings.Host;
            port.Text = settings.Port.ToString();
            room.Text = settings.Room;
            password.Text = settings.Password;
            playerLimit.Text = settings.PlayerLimit.ToString();
        }

        private void ShowSettings()
        {
            using (var dialog = new SettingsForm(settings))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    LoadFields();
                    LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
                    SetStatus("Saved");
                }
            }
        }

        private void LaunchSingleplayer()
        {
            try
            {
                if (!GameInstallation.IsValid(settings.GamePath)) throw new InvalidOperationException("Game not found");
                if (!ConfirmGameVersion()) return;
                Installer.Install(settings.GamePath);
                GameProcessLauncher.Start(settings.GamePath, null, 0, null, null);
                SetStatus("Started");
            }
            catch (Exception ex) { SetStatus("Error: " + ex.Message); }
        }

        private void LaunchMultiplayer(bool create)
        {
            try
            {
                if (!create && invite.Text.Trim().Length > 0 && !ReadInvite())
                    throw new InvalidOperationException("Invalid invite");
                if (!GameInstallation.IsValid(settings.GamePath)) throw new InvalidOperationException("Game not found");
                if (!ConfirmGameVersion()) return;
                string nick = nickname.Text.Trim();
                string address = host.Text.Trim();
                string code = room.Text.Trim().ToUpperInvariant();
                string roomPassword = password.Text;
                int serverPort;
                int maximumPlayers;
                IPAddress parsed = null;
                if (!int.TryParse(port.Text, out serverPort) || serverPort < 1 || serverPort > 65535)
                    throw new InvalidOperationException("Invalid port");
                if (!create && (!IPAddress.TryParse(address, out parsed) || parsed.AddressFamily != AddressFamily.InterNetwork))
                    throw new InvalidOperationException("Invalid host IPv4");
                if (nick.Length == 0 || Encoding.UTF8.GetByteCount(nick) > 24 || nick.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0)
                    throw new InvalidOperationException("Invalid nickname");
                if (!Regex.IsMatch(code, "^[A-Z0-9]{1,16}$"))
                    throw new InvalidOperationException("Invalid room");
                if (Encoding.UTF8.GetByteCount(roomPassword) > 32 || roomPassword.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0)
                    throw new InvalidOperationException("Invalid room password");
                if (!int.TryParse(playerLimit.Text, out maximumPlayers) || maximumPlayers < 2 || maximumPlayers > 10)
                    throw new InvalidOperationException("Players: 2–10");

                settings.Nickname = nick;
                settings.Host = address;
                settings.Port = serverPort;
                settings.Room = code;
                settings.Password = roomPassword;
                settings.PlayerLimit = maximumPlayers;
                settings.Save();

                string endpoint = create || IsOwnAddress(parsed) ? "127.0.0.1" : address;
                Installer.Install(settings.GamePath);
                Installer.WriteConfig(endpoint, serverPort, code, nick, settings.PlayerLimit, settings);
                if (create) server.Start(serverPort);

                GameProcessLauncher.Start(settings.GamePath, endpoint, serverPort, code, nick, roomPassword, create);
                SetStatus(create ? "Hosting | Port: " + serverPort : "Connecting");
            }
            catch (Exception ex) { SetStatus("Error: " + ex.Message); }
        }

        private void LaunchLocalTest()
        {
            try
            {
                if (!GameInstallation.IsValid(settings.GamePath)) throw new InvalidOperationException("Game not found");
                if (!ConfirmGameVersion()) return;
                int serverPort;
                if (!int.TryParse(port.Text, out serverPort) || serverPort < 1 || serverPort > 65535)
                    throw new InvalidOperationException("Invalid port");
                string code = room.Text.Trim().ToUpperInvariant();
                string nick = nickname.Text.Trim();
                string roomPassword = password.Text;
                if (!Regex.IsMatch(code, "^[A-Z0-9]{1,16}$")) throw new InvalidOperationException("Invalid room");
                if (nick.Length == 0 || Encoding.UTF8.GetByteCount(nick) > 24)
                    throw new InvalidOperationException("Invalid nickname");
                if (Encoding.UTF8.GetByteCount(roomPassword) > 32 || roomPassword.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0)
                    throw new InvalidOperationException("Invalid room password");
                settings.Password = roomPassword;
                string guestNick = nick == "Player2" ? "Player1" : "Player2";
                Installer.Install(settings.GamePath);
                Installer.WriteConfig("127.0.0.1", serverPort, code, nick, 2, settings);
                server.Start(serverPort);
                GameProcessLauncher.Start(settings.GamePath, "127.0.0.1", serverPort, code, nick, roomPassword);
                GameProcessLauncher.Start(settings.GamePath, "127.0.0.1", serverPort, code, guestNick, roomPassword, false);
                SetStatus("Local test | Port: " + serverPort);
            }
            catch (Exception ex) { SetStatus("Error: " + ex.Message); }
        }

        private bool ConfirmGameVersion()
        {
            string version = GameInstallation.Version(settings.GamePath);
            if (version == "0.14.0.5.7782") return true;
            return MessageBox.Show(this, "Detected version: " + version + "\nTested version: 0.14.0.5.7782\nContinue?",
                "LegacyMP", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private void ProbeConnection()
        {
            if (invite.Text.Trim().Length > 0 && !ReadInvite())
            { SetStatus("Error: invalid invite"); return; }
            int serverPort;
            IPAddress address;
            string code = room.Text.Trim().ToUpperInvariant();
            string nick = nickname.Text.Trim();
            string secret = password.Text;
            if (!int.TryParse(port.Text, out serverPort) || serverPort < 1 || serverPort > 65535 ||
                !IPAddress.TryParse(host.Text.Trim(), out address) || address.AddressFamily != AddressFamily.InterNetwork ||
                !Regex.IsMatch(code, "^[A-Z0-9]{1,16}$") || nick.Length == 0 ||
                Encoding.UTF8.GetByteCount(nick) > 24 || Encoding.UTF8.GetByteCount(secret) > 32)
            { SetStatus("Error: connection fields"); return; }
            SetStatus("Connecting");
            string endpoint = IsOwnAddress(address) ? "127.0.0.1" : address.ToString();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { SetStatus(ConnectionProbe.Run(endpoint, serverPort, code, nick, secret)); }
                catch (SocketException ex) { SetStatus("Error: " + ex.SocketErrorCode); }
                catch (Exception ex) { SetStatus("Error: " + ex.Message); }
            });
        }

        private bool ReadInvite()
        {
            string address, code;
            int selectedPort;
            if (!RoomInvite.TryParse(invite.Text, out address, out selectedPort, out code)) return false;
            host.Text = address;
            port.Text = selectedPort.ToString();
            room.Text = code;
            invite.Clear();
            return true;
        }

        private static bool IsOwnAddress(IPAddress address)
        {
            if (IPAddress.IsLoopback(address)) return true;
            try
            {
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                    foreach (UnicastIPAddressInformation item in adapter.GetIPProperties().UnicastAddresses)
                        if (item.Address.Equals(address)) return true;
            }
            catch { }
            return false;
        }

        private void SetStatus(string message)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(SetStatus), message); return; }
            status.Text = message;
            if (message.StartsWith("Error:", StringComparison.Ordinal)) LauncherLog.Write(message);
        }

        private void RestoreWindow()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exitRequested && settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                tray.Visible = true;
                return;
            }
            if (!exitRequested && server.Running && e.CloseReason == CloseReason.UserClosing &&
                MessageBox.Show(this, "End hosting session?", "LegacyMP",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
            tray.Visible = false;
            tray.Dispose();
            server.Dispose();
            base.OnFormClosing(e);
        }
    }
}
