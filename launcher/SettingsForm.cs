using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LegacyMP;

internal sealed class SettingsForm : Form
{
	private readonly LauncherSettings settings;

	private readonly TextBox gamePath = new TextBox();

	private readonly TextBox rate = new TextBox();

	private readonly TextBox interpolation = new TextBox();

	private readonly TextBox extrapolation = new TextBox();

	private readonly TextBox snapDistance = new TextBox();

	private readonly TextBox timeout = new TextBox();

	private readonly TextBox spawnGap = new TextBox();

	private readonly CheckBox minimize = new CheckBox();

	private readonly CheckBox autoReconnect = new CheckBox();

	private readonly TextBox reconnectInterval = new TextBox();

	private readonly TextBox reconnectAttempts = new TextBox();

	private readonly CheckBox showRemote = new CheckBox();

	private readonly CheckBox showNames = new CheckBox();

	private readonly TextBox nameDistance = new TextBox();

	private readonly TextBox remoteOpacity = new TextBox();

	private readonly ComboBox preset = new ComboBox();

	private readonly RadioButton lightTheme = new RadioButton();

	private readonly RadioButton darkTheme = new RadioButton();

	private readonly TextBox accent = new TextBox();

	internal SettingsForm(LauncherSettings settings)
	{
		this.settings = settings;
		Text = "LegacyMP Settings";
		Font = SystemFonts.MessageBoxFont;
		AutoScaleMode = AutoScaleMode.Font;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterParent;
		ClientSize = new Size(430, 581);
		ThemeGroupBox themeGroupBox = new ThemeGroupBox
		{
			Text = "Game",
			Location = new Point(12, 10),
			Size = new Size(406, 70)
		};
		gamePath.Text = settings.GamePath;
		gamePath.Location = new Point(12, 28);
		gamePath.Size = new Size(289, 24);
		Button button = new Button
		{
			Text = "Browse...",
			Location = new Point(309, 26),
			Size = new Size(84, 27)
		};
		EventHandler value = (object param0, EventArgs param1) =>
		{
			using FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
			folderBrowserDialog.SelectedPath = gamePath.Text;
			if (folderBrowserDialog.ShowDialog(this) == DialogResult.OK)
			{
				gamePath.Text = folderBrowserDialog.SelectedPath;
			}
		};
		button.Click += value;
		themeGroupBox.Controls.Add(gamePath);
		themeGroupBox.Controls.Add(button);
		Controls.Add(themeGroupBox);
		ThemeGroupBox themeGroupBox2 = new ThemeGroupBox
		{
			Text = "Synchronization",
			Location = new Point(12, 88),
			Size = new Size(406, 288)
		};
		themeGroupBox2.Controls.Add(new Label
		{
			Text = "Preset",
			Location = new Point(12, 26),
			Size = new Size(200, 21)
		});
		preset.DropDownStyle = ComboBoxStyle.DropDownList;
		preset.Items.AddRange(new object[4] { "Custom", "Stable", "Balanced", "Low latency" });
		preset.Location = new Point(294, 23);
		preset.Size = new Size(99, 24);
		preset.SelectedIndexChanged += (object param0, EventArgs param1) =>
		{
			int num2 = 25;
			int num3 = 100;
			int num4 = 100;
			int num5 = 5;
			if (preset.SelectedIndex == 1)
			{
				num2 = 15;
				num3 = 180;
				num4 = 150;
				num5 = 7;
			}
			else if (preset.SelectedIndex == 3)
			{
				num2 = 40;
				num3 = 60;
				num4 = 80;
				num5 = 4;
			}
			else if (preset.SelectedIndex != 2)
			{
				return;
			}
			rate.Text = num2.ToString();
			interpolation.Text = num3.ToString();
			extrapolation.Text = num4.ToString();
			snapDistance.Text = num5.ToString();
		};
		preset.SelectedIndex = 0;
		themeGroupBox2.Controls.Add(preset);
		AddNumber(themeGroupBox2, "Update rate (Hz)", rate, 52, settings.NetworkRate);
		AddNumber(themeGroupBox2, "Interpolation (ms)", interpolation, 80, settings.InterpolationMs);
		AddNumber(themeGroupBox2, "Extrapolation (ms)", extrapolation, 108, settings.MaxExtrapolationMs);
		AddNumber(themeGroupBox2, "Snap distance (m)", snapDistance, 136, settings.SnapMeters);
		AddNumber(themeGroupBox2, "Timeout (ms)", timeout, 164, settings.ConnectionTimeoutMs);
		AddNumber(themeGroupBox2, "Spawn gap (m)", spawnGap, 192, settings.SpawnDistanceMeters);
		autoReconnect.Text = "Auto reconnect";
		autoReconnect.Checked = settings.AutoReconnect == true;
		autoReconnect.Location = new Point(12, 219);
		autoReconnect.Size = new Size(142, 22);
		themeGroupBox2.Controls.Add(autoReconnect);
		themeGroupBox2.Controls.Add(new Label
		{
			Text = "Retry s",
			Location = new Point(157, 219),
			Size = new Size(49, 21)
		});
		reconnectInterval.Location = new Point(207, 218);
		reconnectInterval.Size = new Size(42, 24);
		reconnectInterval.Text = settings.ReconnectIntervalSeconds.ToString();
		themeGroupBox2.Controls.Add(reconnectInterval);
		themeGroupBox2.Controls.Add(new Label
		{
			Text = "Attempts",
			Location = new Point(260, 219),
			Size = new Size(65, 21)
		});
		reconnectAttempts.Location = new Point(330, 218);
		reconnectAttempts.Size = new Size(63, 24);
		reconnectAttempts.Text = settings.ReconnectAttempts.ToString();
		themeGroupBox2.Controls.Add(reconnectAttempts);
		showRemote.Text = "Remote cars";
		showRemote.Checked = settings.ShowRemoteVehicles == true;
		showRemote.Location = new Point(12, 246);
		showRemote.Size = new Size(130, 22);
		themeGroupBox2.Controls.Add(showRemote);
		Controls.Add(themeGroupBox2);
		ThemeGroupBox themeGroupBox3 = new ThemeGroupBox
		{
			Text = "Appearance",
			Location = new Point(12, 384),
			Size = new Size(406, 120)
		};
		lightTheme.Text = "Light";
		lightTheme.Location = new Point(16, 25);
		lightTheme.Size = new Size(90, 22);
		lightTheme.Checked = settings.Theme != "Dark";
		darkTheme.Text = "Dark";
		darkTheme.Location = new Point(118, 25);
		darkTheme.Size = new Size(100, 22);
		darkTheme.Checked = settings.Theme == "Dark";
		lightTheme.CheckedChanged += (object param0, EventArgs param1) =>
		{
			if (lightTheme.Checked)
			{
				PreviewTheme();
			}
		};
		darkTheme.CheckedChanged += (object param0, EventArgs param1) =>
		{
			if (darkTheme.Checked)
			{
				PreviewTheme();
			}
		};
		themeGroupBox3.Controls.Add(lightTheme);
		themeGroupBox3.Controls.Add(darkTheme);
		themeGroupBox3.Controls.Add(new Label
		{
			Text = "Accent",
			Location = new Point(226, 27),
			Size = new Size(52, 20)
		});
		accent.Text = settings.AccentHex;
		accent.Location = new Point(281, 25);
		accent.Size = new Size(67, 24);
		accent.TextChanged += (object param0, EventArgs param1) =>
		{
			PreviewTheme();
		};
		themeGroupBox3.Controls.Add(accent);
		Button colors = new Button
		{
			Text = "...",
			Location = new Point(355, 24),
			Size = new Size(30, 26)
		};
		ContextMenuStrip colorMenu = new ContextMenuStrip();
		string[] array = new string[8] { "Orange", "Arctic Blue", "Ice Cyan", "Emerald", "Amber", "Rose", "Lavender", "Crimson" };
		string[] array2 = new string[8] { "#E9430A", "#83B8E8", "#72DCEB", "#55B98A", "#E4AD68", "#E69AAE", "#B8A0E2", "#D87882" };
		for (int num = 0; num < array.Length; num++)
		{
			string chosen = array2[num];
			colorMenu.Items.Add(array[num], null, (object param0, EventArgs param1) =>
			{
				accent.Text = chosen;
			});
		}
		colorMenu.Items.Add("Custom...", null, (object param0, EventArgs param1) =>
		{
			using ColorDialog colorDialog = new ColorDialog();
			colorDialog.Color = ColorTranslator.FromHtml(Regex.IsMatch(accent.Text, "^#[0-9A-Fa-f]{6}$") ? accent.Text : "#E9430A");
			colorDialog.FullOpen = true;
			if (colorDialog.ShowDialog(this) == DialogResult.OK)
			{
				accent.Text = $"#{colorDialog.Color.R:X2}{colorDialog.Color.G:X2}{colorDialog.Color.B:X2}";
			}
		});
		colorMenu.Items.Add("Reset appearance", null, (object param0, EventArgs param1) =>
		{
			lightTheme.Checked = true;
			accent.Text = "#E9430A";
			showNames.Checked = true;
			nameDistance.Text = "100";
			remoteOpacity.Text = "100";
		});
		colors.Click += (object param0, EventArgs param1) =>
		{
			colorMenu.Show(colors, new Point(0, colors.Height));
		};
		themeGroupBox3.Controls.Add(colors);
		showNames.Text = "Player names";
		showNames.Checked = settings.ShowPlayerNames == true;
		showNames.Location = new Point(16, 56);
		showNames.Size = new Size(130, 22);
		themeGroupBox3.Controls.Add(showNames);
		themeGroupBox3.Controls.Add(new Label
		{
			Text = "Distance (m)",
			Location = new Point(192, 58),
			Size = new Size(93, 20)
		});
		nameDistance.Text = settings.NameplateDistance.ToString();
		nameDistance.Location = new Point(294, 55);
		nameDistance.Size = new Size(99, 24);
		themeGroupBox3.Controls.Add(nameDistance);
		themeGroupBox3.Controls.Add(new Label
		{
			Text = "Remote opacity (%)",
			Location = new Point(16, 85),
			Size = new Size(190, 20)
		});
		remoteOpacity.Text = settings.RemoteOpacityPercent.ToString();
		remoteOpacity.Location = new Point(294, 82);
		remoteOpacity.Size = new Size(99, 24);
		themeGroupBox3.Controls.Add(remoteOpacity);
		Controls.Add(themeGroupBox3);
		minimize.Text = "Minimize to tray on close";
		minimize.Checked = settings.MinimizeToTray;
		minimize.Location = new Point(16, 516);
		minimize.Size = new Size(220, 22);
		Controls.Add(minimize);
		Button button2 = new Button
		{
			Text = "Save",
			Location = new Point(250, 542),
			Size = new Size(80, 27),
			Tag = "primary"
		};
		Button button3 = new Button
		{
			Text = "Cancel",
			Location = new Point(338, 542),
			Size = new Size(80, 27),
			DialogResult = DialogResult.Cancel
		};
		button2.Click += (object param0, EventArgs param1) =>
		{
			Save();
		};
		Controls.Add(button2);
		Controls.Add(button3);
		AcceptButton = button2;
		CancelButton = button3;
		LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
	}

	private static void AddNumber(Control parent, string caption, TextBox field, int top, int value)
	{
		parent.Controls.Add(new Label
		{
			Text = caption,
			Location = new Point(12, top + 2),
			Size = new Size(200, 21)
		});
		field.Location = new Point(294, top);
		field.Size = new Size(99, 24);
		field.Text = value.ToString();
		parent.Controls.Add(field);
	}

	private void PreviewTheme()
	{
		string accentHex = (Regex.IsMatch(accent.Text, "^#[0-9A-Fa-f]{6}$") ? accent.Text : settings.AccentHex);
		LauncherTheme.Apply(this, darkTheme.Checked ? "Dark" : "Light", accentHex);
	}

	private static bool ReadNumber(TextBox field, int minimum, int maximum, out int value)
	{
		if (int.TryParse(field.Text, out value) && value >= minimum)
		{
			return value <= maximum;
		}
		return false;
	}

	private void Save()
	{
		if (!ReadNumber(rate, 10, 60, out var value) || !ReadNumber(interpolation, 50, 300, out var value2) || !ReadNumber(extrapolation, 0, 500, out var value3) || !ReadNumber(snapDistance, 2, 20, out var value4) || !ReadNumber(timeout, 3000, 30000, out var value5) || !ReadNumber(spawnGap, 4, 12, out var value6) || !ReadNumber(reconnectInterval, 3, 30, out var value7) || !ReadNumber(reconnectAttempts, 1, 100, out var value8) || !ReadNumber(nameDistance, 20, 500, out var value9) || !ReadNumber(remoteOpacity, 20, 100, out var value10))
		{
			MessageBox.Show(this, "Error: synchronization values", "LegacyMP", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			return;
		}
		settings.GamePath = gamePath.Text.Trim();
		settings.NetworkRate = value;
		settings.InterpolationMs = value2;
		settings.MaxExtrapolationMs = value3;
		settings.SnapMeters = value4;
		settings.ConnectionTimeoutMs = value5;
		settings.SpawnDistanceMeters = value6;
		settings.AutoReconnect = autoReconnect.Checked;
		settings.ReconnectIntervalSeconds = value7;
		settings.ReconnectAttempts = value8;
		settings.ShowRemoteVehicles = showRemote.Checked;
		settings.ShowPlayerNames = showNames.Checked;
		settings.NameplateDistance = value9;
		settings.RemoteOpacityPercent = value10;
		settings.MinimizeToTray = minimize.Checked;
		settings.Theme = (darkTheme.Checked ? "Dark" : "Light");
		if (!Regex.IsMatch(accent.Text.Trim(), "^#[0-9A-Fa-f]{6}$"))
		{
			MessageBox.Show(this, "Error: accent HEX", "LegacyMP", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			return;
		}
		settings.AccentHex = accent.Text.Trim().ToUpperInvariant();
		try
		{
			settings.Save();
			DialogResult = DialogResult.OK;
			Close();
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, "Error: " + ex.Message, "LegacyMP", MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
	}
}
