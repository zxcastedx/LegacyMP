using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace LegacyMP;

internal sealed class MainForm : Form
{
	private readonly LauncherSettings settings;

	private readonly RelayServer server;

	private UdpBridge bridge;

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
		ThemeGroupBox themeGroupBox = new ThemeGroupBox
		{
			Text = "BeamNG.drive 0.14",
			Location = new Point(12, 10),
			Size = new Size(456, 72)
		};
		gamePath.Location = new Point(12, 27);
		gamePath.Size = new Size(340, 24);
		gamePath.ReadOnly = true;
		gamePath.TabStop = false;
		Button button = new Button
		{
			Text = "Settings...",
			Location = new Point(360, 25),
			Size = new Size(84, 27)
		};
		EventHandler value = (object param0, EventArgs param1) =>
		{
			ShowSettings();
		};
		button.Click += value;
		themeGroupBox.Controls.Add(gamePath);
		themeGroupBox.Controls.Add(button);
		Controls.Add(themeGroupBox);
		Panel singleplayerPage = new Panel
		{
			Location = new Point(12, 130),
			Size = new Size(456, 298)
		};
		Button button2 = new Button
		{
			Text = "Play BeamNG.drive",
			Location = new Point(12, 42),
			Size = new Size(432, 34),
			Tag = "primary"
		};
		button2.Click += (object param0, EventArgs param1) =>
		{
			LaunchSingleplayer();
		};
		singleplayerPage.Controls.Add(button2);
		singleplayerPage.Controls.Add(new Label
		{
			Text = "Singleplayer",
			Location = new Point(12, 13),
			Size = new Size(250, 21)
		});
		Controls.Add(singleplayerPage);
		Panel multiplayerPage = new Panel
		{
			Location = new Point(12, 130),
			Size = new Size(456, 298),
			Visible = false
		};
		ThemeGroupBox themeGroupBox2 = new ThemeGroupBox
		{
			Text = "Room",
			Location = new Point(0, 0),
			Size = new Size(456, 250)
		};
		AddField(themeGroupBox2, "Nickname", nickname, 26, 288);
		AddField(themeGroupBox2, "Invite", invite, 55, 257);
		Button button3 = new Button
		{
			Text = "Paste",
			Location = new Point(365, 54),
			Size = new Size(70, 27)
		};
		button3.Click += (object param0, EventArgs param1) =>
		{
			if (Clipboard.ContainsText())
			{
				invite.Text = Clipboard.GetText().Trim();
				SetStatus(ReadInvite() ? "Invite applied" : "Error: invalid invite");
			}
		};
		themeGroupBox2.Controls.Add(button3);
		AddField(themeGroupBox2, "Host IPv4", host, 84, 288);
		AddField(themeGroupBox2, "Port", port, 113, 110);
		AddField(themeGroupBox2, "Room", room, 142, 180);
		Button button4 = new Button
		{
			Text = "New",
			Location = new Point(289, 141),
			Size = new Size(70, 27)
		};
		button4.Click += (object param0, EventArgs param1) =>
		{
			room.Text = "LMP" + Guid.NewGuid().ToString("N").Substring(0, 7)
				.ToUpperInvariant();
		};
		Button copy = new Button
		{
			Text = "Copy",
			Location = new Point(365, 141),
			Size = new Size(70, 27)
		};
		copy.Click += (object param0, EventArgs param1) =>
		{
			string code = room.Text.Trim().ToUpperInvariant();
			if (!int.TryParse(port.Text, out var selectedPort) || selectedPort < 1 || selectedPort > 65535 || !Regex.IsMatch(code, "^[A-Z0-9]{1,16}$"))
			{
				SetStatus("Error: invite fields");
				return;
			}
			Action<string> copyAddress = (string preferredHost) =>
			{
				invite.Text = RoomInvite.Create(preferredHost, selectedPort, code);
				Clipboard.SetText(invite.Text);
				SetStatus("Invite copied");
			};
			try
			{
				if (IPAddress.TryParse(host.Text.Trim(), out var address) && !IPAddress.IsLoopback(address) && RoomInvite.LocalAddresses().Contains(address.ToString()))
				{
					copyAddress(address.ToString());
				}
				else
				{
					List<string> list = RoomInvite.LocalAddresses();
					if (list.Count == 0)
					{
						throw new InvalidOperationException("No LAN IPv4");
					}
					if (list.Count == 1)
					{
						copyAddress(list[0]);
					}
					else
					{
						ContextMenuStrip menu = new ContextMenuStrip();
						foreach (string item in list)
						{
							string choice = item;
							menu.Items.Add(choice, null, (object obj, EventArgs e) =>
							{
								copyAddress(choice);
								menu.Dispose();
							});
						}
						menu.Show(copy, new Point(0, copy.Height));
						SetStatus("Select IPv4");
					}
				}
			}
			catch (Exception ex)
			{
				SetStatus("Error: " + ex.Message);
			}
		};
		themeGroupBox2.Controls.Add(button4);
		themeGroupBox2.Controls.Add(copy);
		AddField(themeGroupBox2, "Password", password, 171, 180);
		password.UseSystemPasswordChar = true;
		themeGroupBox2.Controls.Add(new Label
		{
			Text = "Players",
			Location = new Point(289, 174),
			Size = new Size(54, 20),
			TextAlign = ContentAlignment.MiddleLeft
		});
		playerLimit.Location = new Point(352, 171);
		playerLimit.Size = new Size(72, 24);
		playerLimit.MouseWheel += (object sender, MouseEventArgs e) =>
		{
			if (!int.TryParse(playerLimit.Text, out var result))
			{
				result = 2;
			}
			playerLimit.Text = Math.Max(2, Math.Min(10, result + Math.Sign(e.Delta))).ToString();
			playerLimit.SelectAll();
		};
		playerLimit.KeyDown += (object sender, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
			{
				if (!int.TryParse(playerLimit.Text, out var result))
				{
					result = 2;
				}
				playerLimit.Text = Math.Max(2, Math.Min(10, result + ((e.KeyCode == Keys.Up) ? 1 : (-1)))).ToString();
				playerLimit.SelectAll();
				e.Handled = true;
				e.SuppressKeyPress = true;
			}
		};
		themeGroupBox2.Controls.Add(playerLimit);
		Button button5 = new Button
		{
			Text = "Host",
			Location = new Point(12, 207),
			Size = new Size(211, 31),
			Tag = "primary"
		};
		Button button6 = new Button
		{
			Text = "Connect",
			Location = new Point(233, 207),
			Size = new Size(211, 31)
		};
		button5.Click += (object param0, EventArgs param1) =>
		{
			LaunchMultiplayer(create: true);
		};
		button6.Click += (object param0, EventArgs param1) =>
		{
			LaunchMultiplayer(create: false);
		};
		themeGroupBox2.Controls.Add(button5);
		themeGroupBox2.Controls.Add(button6);
		multiplayerPage.Controls.Add(themeGroupBox2);
		Button button7 = new Button
		{
			Text = "Local test",
			Location = new Point(0, 260),
			Size = new Size(222, 30)
		};
		button7.Click += (object param0, EventArgs param1) =>
		{
			LaunchLocalTest();
		};
		multiplayerPage.Controls.Add(button7);
		Button button8 = new Button
		{
			Text = "Connection test",
			Location = new Point(230, 260),
			Size = new Size(226, 30)
		};
		button8.Click += (object param0, EventArgs param1) =>
		{
			ProbeConnection();
		};
		multiplayerPage.Controls.Add(button8);
		Controls.Add(multiplayerPage);
		Panel aboutPage = AboutView.Create();
		aboutPage.Visible = false;
		Controls.Add(aboutPage);
		Button playTab = new Button
		{
			Text = "Play",
			Location = new Point(12, 91),
			Size = new Size(146, 30),
			Tag = "primary"
		};
		Button multiplayerTab = new Button
		{
			Text = "Multiplayer",
			Location = new Point(167, 91),
			Size = new Size(146, 30)
		};
		Button aboutTab = new Button
		{
			Text = "About",
			Location = new Point(322, 91),
			Size = new Size(146, 30)
		};
		Action<Panel, Button> selectPage = (Panel page, Button active) =>
		{
			ClientSize = new Size(480, (page == aboutPage) ? 535 : 458);
			singleplayerPage.Visible = page == singleplayerPage;
			multiplayerPage.Visible = page == multiplayerPage;
			aboutPage.Visible = page == aboutPage;
			playTab.Tag = ((active == playTab) ? "primary" : null);
			multiplayerTab.Tag = ((active == multiplayerTab) ? "primary" : null);
			aboutTab.Tag = ((active == aboutTab) ? "primary" : null);
			LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
		};
		playTab.Click += (object param0, EventArgs param1) =>
		{
			selectPage(singleplayerPage, playTab);
		};
		multiplayerTab.Click += (object param0, EventArgs param1) =>
		{
			selectPage(multiplayerPage, multiplayerTab);
		};
		aboutTab.Click += (object param0, EventArgs param1) =>
		{
			selectPage(aboutPage, aboutTab);
		};
		Controls.Add(playTab);
		Controls.Add(multiplayerTab);
		Controls.Add(aboutTab);
		StatusStrip statusStrip = new StatusStrip
		{
			SizingGrip = false
		};
		statusStrip.Items.Add(status);
		Controls.Add(statusStrip);
		ContextMenuStrip contextMenuStrip = (statusStrip.ContextMenuStrip = new ContextMenuStrip
		{
			Items = 
			{
				{
					"Open",
					(Image)null,
					(EventHandler)((object param0, EventArgs param1) =>
					{
						RestoreWindow();
					})
				},
				{
					"Profile",
					(Image)null,
					(EventHandler)((object param0, EventArgs param1) =>
					{
						using ProfileForm profileForm = new ProfileForm(settings);
						profileForm.ShowDialog(this);
					})
				},
				{
					"Changelog",
					(Image)null,
					(EventHandler)((object param0, EventArgs param1) =>
					{
						using ChangelogForm changelogForm = new ChangelogForm(settings);
						changelogForm.ShowDialog(this);
					})
				},
				{
					"Diagnostics",
					(Image)null,
					(EventHandler)((object param0, EventArgs param1) =>
					{
						try
						{
							SetStatus("Report: " + DiagnosticsReport.Save(settings, server.Running));
						}
						catch (Exception ex)
						{
							SetStatus("Error: " + ex.Message);
						}
					})
				},
				{
					"About",
					(Image)null,
					(EventHandler)((object param0, EventArgs param1) =>
					{
						RestoreWindow();
						aboutTab.PerformClick();
					})
				},
				{
					"Exit",
					(Image)null,
					(EventHandler)((object param0, EventArgs param1) =>
					{
						exitRequested = true;
						Close();
					})
				}
			}
		});
		Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
		tray = new NotifyIcon
		{
			Icon = Icon,
			Text = "LegacyMP",
			ContextMenuStrip = contextMenuStrip
		};
		tray.DoubleClick += (object param0, EventArgs param1) =>
		{
			RestoreWindow();
		};
		LoadFields();
		LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
	}

	private static void AddField(Control parent, string caption, TextBox field, int top, int width)
	{
		parent.Controls.Add(new Label
		{
			Text = caption,
			Location = new Point(12, top + 3),
			Size = new Size(86, 20),
			TextAlign = ContentAlignment.MiddleLeft
		});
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
		using SettingsForm settingsForm = new SettingsForm(settings);
		if (settingsForm.ShowDialog(this) == DialogResult.OK)
		{
			LoadFields();
			LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
			SetStatus("Saved");
		}
	}

	private void LaunchSingleplayer()
	{
		try
		{
			if (!GameInstallation.IsValid(settings.GamePath))
			{
				throw new InvalidOperationException("Game not found");
			}
			if (ConfirmGameVersion())
			{
				Installer.Install(settings.GamePath);
				GameProcessLauncher.Start(settings.GamePath, null, 0, null, null);
				SetStatus("Started");
			}
		}
		catch (Exception ex)
		{
			SetStatus("Error: " + ex.Message);
		}
	}

	private void LaunchMultiplayer(bool create)
	{
		try
		{
			if (!create && invite.Text.Trim().Length > 0 && !ReadInvite())
			{
				throw new InvalidOperationException("Invalid invite");
			}
			if (!GameInstallation.IsValid(settings.GamePath))
			{
				throw new InvalidOperationException("Game not found");
			}
			if (!ConfirmGameVersion())
			{
				return;
			}
			string text = nickname.Text.Trim();
			string text2 = host.Text.Trim();
			string input = room.Text.Trim().ToUpperInvariant();
			string text3 = password.Text;
			IPAddress address = null;
			if (!int.TryParse(port.Text, out var result) || result < 1 || result > 65535)
			{
				throw new InvalidOperationException("Invalid port");
			}
			if (!IPAddress.TryParse(text2, out address) || address.AddressFamily != AddressFamily.InterNetwork)
			{
				throw new InvalidOperationException("Invalid host IPv4");
			}
			if (create && !IsOwnAddress(address))
			{
				throw new InvalidOperationException("Host IPv4 is not on this PC");
			}
			if (text.Length == 0 || Encoding.UTF8.GetByteCount(text) > 24 || text.IndexOfAny(new char[3] { '\r', '\n', '\t' }) >= 0)
			{
				throw new InvalidOperationException("Invalid nickname");
			}
			if (!Regex.IsMatch(input, "^[A-Z0-9]{1,16}$"))
			{
				throw new InvalidOperationException("Invalid room");
			}
			if (Encoding.UTF8.GetByteCount(text3) > 32 || text3.IndexOfAny(new char[3] { '\r', '\n', '\t' }) >= 0)
			{
				throw new InvalidOperationException("Invalid room password");
			}
			if (!int.TryParse(playerLimit.Text, out var result2) || result2 < 2 || result2 > 10)
			{
				throw new InvalidOperationException("Players: 2–10");
			}
			settings.Nickname = text;
			settings.Host = text2;
			settings.Port = result;
			settings.Room = input;
			settings.Password = text3;
			settings.PlayerLimit = result2;
			settings.Save();
			UdpBridge udpBridge = null;
			try
			{
				if (!create && !IsOwnAddress(address))
				{
					udpBridge = new UdpBridge(address, result);
				}
				int num = udpBridge?.Port ?? result;
				Installer.Install(settings.GamePath);
				Installer.WriteConfig("127.0.0.1", num, input, text, settings.PlayerLimit, settings, text2, result);
				if (create)
				{
					server.Start(result);
				}
				GameProcessLauncher.Start(settings.GamePath, "127.0.0.1", num, input, text, text3, create, text2, result);
				if (bridge != null)
				{
					bridge.Dispose();
				}
				bridge = udpBridge;
				udpBridge = null;
				SetStatus(create ? ("Hosting: " + text2 + ":" + result) : "Connecting");
			}
			finally
			{
				udpBridge?.Dispose();
			}
		}
		catch (Exception ex)
		{
			SetStatus("Error: " + ex.Message);
		}
	}

	private void LaunchLocalTest()
	{
		try
		{
			if (!GameInstallation.IsValid(settings.GamePath))
			{
				throw new InvalidOperationException("Game not found");
			}
			if (ConfirmGameVersion())
			{
				if (!int.TryParse(port.Text, out var result) || result < 1 || result > 65535)
				{
					throw new InvalidOperationException("Invalid port");
				}
				string input = room.Text.Trim().ToUpperInvariant();
				string text = nickname.Text.Trim();
				string text2 = password.Text;
				if (!Regex.IsMatch(input, "^[A-Z0-9]{1,16}$"))
				{
					throw new InvalidOperationException("Invalid room");
				}
				if (text.Length == 0 || Encoding.UTF8.GetByteCount(text) > 24)
				{
					throw new InvalidOperationException("Invalid nickname");
				}
				if (Encoding.UTF8.GetByteCount(text2) > 32 || text2.IndexOfAny(new char[3] { '\r', '\n', '\t' }) >= 0)
				{
					throw new InvalidOperationException("Invalid room password");
				}
				settings.Password = text2;
				string text3 = ((text == "Player2") ? "Player1" : "Player2");
				Installer.Install(settings.GamePath);
				Installer.WriteConfig("127.0.0.1", result, input, text, 2, settings);
				server.Start(result);
				GameProcessLauncher.Start(settings.GamePath, "127.0.0.1", result, input, text, text2);
				GameProcessLauncher.Start(settings.GamePath, "127.0.0.1", result, input, text3, text2, createRoom: false);
				SetStatus("Local test | Port: " + result);
			}
		}
		catch (Exception ex)
		{
			SetStatus("Error: " + ex.Message);
		}
	}

	private bool ConfirmGameVersion()
	{
		string text = GameInstallation.Version(settings.GamePath);
		if (text == "0.14.0.5.7782")
		{
			return true;
		}
		return MessageBox.Show(this, "Detected version: " + text + "\nTested version: 0.14.0.5.7782\nContinue?", "LegacyMP", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation) == DialogResult.Yes;
	}

	private void ProbeConnection()
	{
		if (invite.Text.Trim().Length > 0 && !ReadInvite())
		{
			SetStatus("Error: invalid invite");
			return;
		}
		string code = room.Text.Trim().ToUpperInvariant();
		string nick = nickname.Text.Trim();
		string secret = password.Text;
		if (!int.TryParse(port.Text, out var serverPort) || serverPort < 1 || serverPort > 65535 || !IPAddress.TryParse(host.Text.Trim(), out var address) || address.AddressFamily != AddressFamily.InterNetwork || !Regex.IsMatch(code, "^[A-Z0-9]{1,16}$") || nick.Length == 0 || Encoding.UTF8.GetByteCount(nick) > 24 || Encoding.UTF8.GetByteCount(secret) > 32)
		{
			SetStatus("Error: connection fields");
			return;
		}
		SetStatus("Connecting");
		string endpoint = (IsOwnAddress(address) ? "127.0.0.1" : address.ToString());
		ThreadPool.QueueUserWorkItem((object param0) =>
		{
			try
			{
				SetStatus(ConnectionProbe.Run(endpoint, serverPort, code, nick, secret));
			}
			catch (SocketException ex)
			{
				SetStatus("Error: " + ex.SocketErrorCode);
			}
			catch (Exception ex2)
			{
				SetStatus("Error: " + ex2.Message);
			}
		});
	}

	private bool ReadInvite()
	{
		if (!RoomInvite.TryParse(invite.Text, out var text, out var num, out var text2))
		{
			return false;
		}
		host.Text = text;
		port.Text = num.ToString();
		room.Text = text2;
		invite.Clear();
		return true;
	}

	private static bool IsOwnAddress(IPAddress address)
	{
		if (IPAddress.IsLoopback(address))
		{
			return true;
		}
		try
		{
			NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
			foreach (NetworkInterface networkInterface in allNetworkInterfaces)
			{
				foreach (UnicastIPAddressInformation unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
				{
					if (unicastAddress.Address.Equals(address))
					{
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private void SetStatus(string message)
	{
		if (IsDisposed || Disposing)
		{
			return;
		}
		if (InvokeRequired)
		{
			BeginInvoke(new Action<string>(SetStatus), message);
			return;
		}
		status.Text = message;
		if (message.StartsWith("Error:", StringComparison.Ordinal))
		{
			LauncherLog.Write(message);
		}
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
		if (!exitRequested && server.Running && e.CloseReason == CloseReason.UserClosing && MessageBox.Show(this, "End hosting session?", "LegacyMP", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
		{
			e.Cancel = true;
			return;
		}
		tray.Visible = false;
		tray.Dispose();
		if (bridge != null)
		{
			bridge.Dispose();
		}
		server.Dispose();
		base.OnFormClosing(e);
	}
}
