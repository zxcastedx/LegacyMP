using System;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;

namespace LegacyMP
{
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

            var game = new ThemeGroupBox { Text = "Game", Location = new Point(12, 10), Size = new Size(406, 70) };
            gamePath.Text = settings.GamePath;
            gamePath.Location = new Point(12, 28);
            gamePath.Size = new Size(289, 24);
            var browse = new Button { Text = "Browse...", Location = new Point(309, 26), Size = new Size(84, 27) };
            browse.Click += delegate
            {
                using (var picker = new FolderBrowserDialog())
                {
                    picker.SelectedPath = gamePath.Text;
                    if (picker.ShowDialog(this) == DialogResult.OK) gamePath.Text = picker.SelectedPath;
                }
            };
            game.Controls.Add(gamePath);
            game.Controls.Add(browse);
            Controls.Add(game);

            var network = new ThemeGroupBox { Text = "Synchronization", Location = new Point(12, 88), Size = new Size(406, 288) };
            network.Controls.Add(new Label { Text = "Preset", Location = new Point(12, 26), Size = new Size(200, 21) });
            preset.DropDownStyle = ComboBoxStyle.DropDownList;
            preset.Items.AddRange(new object[] { "Custom", "Stable", "Balanced", "Low latency" });
            preset.Location = new Point(294, 23);
            preset.Size = new Size(99, 24);
            preset.SelectedIndexChanged += delegate
            {
                int hz = 25, delay = 100, prediction = 100, snap = 5;
                if (preset.SelectedIndex == 1) { hz = 15; delay = 180; prediction = 150; snap = 7; }
                else if (preset.SelectedIndex == 3) { hz = 40; delay = 60; prediction = 80; snap = 4; }
                else if (preset.SelectedIndex != 2) return;
                rate.Text = hz.ToString(); interpolation.Text = delay.ToString();
                extrapolation.Text = prediction.ToString(); snapDistance.Text = snap.ToString();
            };
            preset.SelectedIndex = 0;
            network.Controls.Add(preset);
            AddNumber(network, "Update rate (Hz)", rate, 52, settings.NetworkRate);
            AddNumber(network, "Interpolation (ms)", interpolation, 80, settings.InterpolationMs);
            AddNumber(network, "Extrapolation (ms)", extrapolation, 108, settings.MaxExtrapolationMs);
            AddNumber(network, "Snap distance (m)", snapDistance, 136, settings.SnapMeters);
            AddNumber(network, "Timeout (ms)", timeout, 164, settings.ConnectionTimeoutMs);
            AddNumber(network, "Spawn gap (m)", spawnGap, 192, settings.SpawnDistanceMeters);
            autoReconnect.Text = "Auto reconnect";
            autoReconnect.Checked = settings.AutoReconnect == true;
            autoReconnect.Location = new Point(12, 219);
            autoReconnect.Size = new Size(142, 22);
            network.Controls.Add(autoReconnect);
            network.Controls.Add(new Label { Text = "Retry s", Location = new Point(157, 219), Size = new Size(49, 21) });
            reconnectInterval.Location = new Point(207, 218);
            reconnectInterval.Size = new Size(42, 24);
            reconnectInterval.Text = settings.ReconnectIntervalSeconds.ToString();
            network.Controls.Add(reconnectInterval);
            network.Controls.Add(new Label { Text = "Attempts", Location = new Point(260, 219), Size = new Size(65, 21) });
            reconnectAttempts.Location = new Point(330, 218);
            reconnectAttempts.Size = new Size(63, 24);
            reconnectAttempts.Text = settings.ReconnectAttempts.ToString();
            network.Controls.Add(reconnectAttempts);
            showRemote.Text = "Remote cars";
            showRemote.Checked = settings.ShowRemoteVehicles == true;
            showRemote.Location = new Point(12, 246);
            showRemote.Size = new Size(130, 22);
            network.Controls.Add(showRemote);
            Controls.Add(network);

            var appearance = new ThemeGroupBox { Text = "Appearance", Location = new Point(12, 384), Size = new Size(406, 120) };
            lightTheme.Text = "Light";
            lightTheme.Location = new Point(16, 25);
            lightTheme.Size = new Size(90, 22);
            lightTheme.Checked = settings.Theme != "Dark";
            darkTheme.Text = "Dark";
            darkTheme.Location = new Point(118, 25);
            darkTheme.Size = new Size(100, 22);
            darkTheme.Checked = settings.Theme == "Dark";
            lightTheme.CheckedChanged += delegate { if (lightTheme.Checked) PreviewTheme(); };
            darkTheme.CheckedChanged += delegate { if (darkTheme.Checked) PreviewTheme(); };
            appearance.Controls.Add(lightTheme);
            appearance.Controls.Add(darkTheme);
            appearance.Controls.Add(new Label { Text = "Accent", Location = new Point(226, 27), Size = new Size(52, 20) });
            accent.Text = settings.AccentHex;
            accent.Location = new Point(281, 25);
            accent.Size = new Size(67, 24);
            accent.TextChanged += delegate { PreviewTheme(); };
            appearance.Controls.Add(accent);
            var colors = new Button { Text = "...", Location = new Point(355, 24), Size = new Size(30, 26) };
            var colorMenu = new ContextMenuStrip();
            string[] names = { "Orange", "Arctic Blue", "Ice Cyan", "Emerald", "Amber", "Rose", "Lavender", "Crimson" };
            string[] hexes = { "#E9430A", "#83B8E8", "#72DCEB", "#55B98A", "#E4AD68", "#E69AAE", "#B8A0E2", "#D87882" };
            for (int i = 0; i < names.Length; i++)
            {
                string chosen = hexes[i];
                colorMenu.Items.Add(names[i], null, delegate { accent.Text = chosen; });
            }
            colorMenu.Items.Add("Custom...", null, delegate {
                using (var picker = new ColorDialog())
                {
                    picker.Color = ColorTranslator.FromHtml(Regex.IsMatch(accent.Text, "^#[0-9A-Fa-f]{6}$") ? accent.Text : "#E9430A");
                    picker.FullOpen = true;
                    if (picker.ShowDialog(this) == DialogResult.OK)
                        accent.Text = string.Format("#{0:X2}{1:X2}{2:X2}", picker.Color.R, picker.Color.G, picker.Color.B);
                }
            });
            colorMenu.Items.Add("Reset appearance", null, delegate {
                lightTheme.Checked = true;
                accent.Text = "#E9430A";
                showNames.Checked = true;
                nameDistance.Text = "100";
                remoteOpacity.Text = "100";
            });
            colors.Click += delegate { colorMenu.Show(colors, new Point(0, colors.Height)); };
            appearance.Controls.Add(colors);
            showNames.Text = "Player names";
            showNames.Checked = settings.ShowPlayerNames == true;
            showNames.Location = new Point(16, 56);
            showNames.Size = new Size(130, 22);
            appearance.Controls.Add(showNames);
            appearance.Controls.Add(new Label { Text = "Distance (m)", Location = new Point(192, 58), Size = new Size(93, 20) });
            nameDistance.Text = settings.NameplateDistance.ToString();
            nameDistance.Location = new Point(294, 55);
            nameDistance.Size = new Size(99, 24);
            appearance.Controls.Add(nameDistance);
            appearance.Controls.Add(new Label { Text = "Remote opacity (%)", Location = new Point(16, 85), Size = new Size(190, 20) });
            remoteOpacity.Text = settings.RemoteOpacityPercent.ToString();
            remoteOpacity.Location = new Point(294, 82);
            remoteOpacity.Size = new Size(99, 24);
            appearance.Controls.Add(remoteOpacity);
            Controls.Add(appearance);

            minimize.Text = "Minimize to tray on close";
            minimize.Checked = settings.MinimizeToTray;
            minimize.Location = new Point(16, 516);
            minimize.Size = new Size(220, 22);
            Controls.Add(minimize);

            var save = new Button { Text = "Save", Location = new Point(250, 542), Size = new Size(80, 27), Tag = "primary" };
            var cancel = new Button { Text = "Cancel", Location = new Point(338, 542), Size = new Size(80, 27), DialogResult = DialogResult.Cancel };
            save.Click += delegate { Save(); };
            Controls.Add(save);
            Controls.Add(cancel);
            AcceptButton = save;
            CancelButton = cancel;
            LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
        }

        private static void AddNumber(Control parent, string caption, TextBox field, int top, int value)
        {
            parent.Controls.Add(new Label { Text = caption, Location = new Point(12, top + 2), Size = new Size(200, 21) });
            field.Location = new Point(294, top);
            field.Size = new Size(99, 24);
            field.Text = value.ToString();
            parent.Controls.Add(field);
        }

        private void PreviewTheme()
        {
            string color = Regex.IsMatch(accent.Text, "^#[0-9A-Fa-f]{6}$") ? accent.Text : settings.AccentHex;
            LauncherTheme.Apply(this, darkTheme.Checked ? "Dark" : "Light", color);
        }

        private static bool ReadNumber(TextBox field, int minimum, int maximum, out int value)
        {
            return int.TryParse(field.Text, out value) && value >= minimum && value <= maximum;
        }

        private void Save()
        {
            int networkRate, interpolationMs, extrapolationMs, snapMeters, timeoutMs, gapMeters, labelMeters, retrySeconds, retryAttempts, opacity;
            if (!ReadNumber(rate, 10, 60, out networkRate) ||
                !ReadNumber(interpolation, 50, 300, out interpolationMs) ||
                !ReadNumber(extrapolation, 0, 500, out extrapolationMs) ||
                !ReadNumber(snapDistance, 2, 20, out snapMeters) ||
                !ReadNumber(timeout, 3000, 30000, out timeoutMs) ||
                !ReadNumber(spawnGap, 4, 12, out gapMeters) ||
                !ReadNumber(reconnectInterval, 3, 30, out retrySeconds) ||
                !ReadNumber(reconnectAttempts, 1, 100, out retryAttempts) ||
                !ReadNumber(nameDistance, 20, 500, out labelMeters) ||
                !ReadNumber(remoteOpacity, 20, 100, out opacity))
            {
                MessageBox.Show(this, "Error: synchronization values", "LegacyMP", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            settings.GamePath = gamePath.Text.Trim();
            settings.NetworkRate = networkRate;
            settings.InterpolationMs = interpolationMs;
            settings.MaxExtrapolationMs = extrapolationMs;
            settings.SnapMeters = snapMeters;
            settings.ConnectionTimeoutMs = timeoutMs;
            settings.SpawnDistanceMeters = gapMeters;
            settings.AutoReconnect = autoReconnect.Checked;
            settings.ReconnectIntervalSeconds = retrySeconds;
            settings.ReconnectAttempts = retryAttempts;
            settings.ShowRemoteVehicles = showRemote.Checked;
            settings.ShowPlayerNames = showNames.Checked;
            settings.NameplateDistance = labelMeters;
            settings.RemoteOpacityPercent = opacity;
            settings.MinimizeToTray = minimize.Checked;
            settings.Theme = darkTheme.Checked ? "Dark" : "Light";
            if (!Regex.IsMatch(accent.Text.Trim(), "^#[0-9A-Fa-f]{6}$"))
            {
                MessageBox.Show(this, "Error: accent HEX", "LegacyMP", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            settings.AccentHex = accent.Text.Trim().ToUpperInvariant();
            try
            {
                settings.Save();
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex) { MessageBox.Show(this, "Error: " + ex.Message, "LegacyMP", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
