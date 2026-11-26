using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LegacyMP
{
    internal sealed class SetupForm : Form
    {
        private readonly LauncherSettings settings;
        private readonly TextBox gamePath = new TextBox();
        private readonly TextBox nickname = new TextBox();
        private readonly Label status = new Label();
        private readonly ComboBox avatarColor = new ComboBox();
        private string avatarSource;

        internal SetupForm(LauncherSettings settings)
        {
            this.settings = settings;
            Text = "LegacyMP Setup";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(450, 205);
            Controls.Add(new Label { Text = "Game folder", Location = new Point(12, 15), Size = new Size(110, 20) });
            gamePath.Text = settings.GamePath;
            gamePath.Location = new Point(12, 39);
            gamePath.Size = new Size(306, 24);
            Controls.Add(gamePath);
            var browse = new Button { Text = "Browse...", Location = new Point(326, 37), Size = new Size(112, 27) };
            browse.Click += delegate
            {
                using (var picker = new FolderBrowserDialog())
                    if (picker.ShowDialog(this) == DialogResult.OK) gamePath.Text = picker.SelectedPath;
            };
            Controls.Add(browse);
            var search = new Button { Text = "Find game", Location = new Point(326, 70), Size = new Size(112, 27) };
            search.Click += delegate
            {
                string[] found = GameInstallation.FindCommonInstallations();
                if (found.Length > 0) gamePath.Text = found[0];
                status.Text = found.Length > 0 ? "Found: " + found.Length : "Game not found";
            };
            Controls.Add(search);
            Controls.Add(new Label { Text = "Nickname", Location = new Point(12, 75), Size = new Size(110, 20) });
            nickname.Text = settings.Nickname;
            nickname.Location = new Point(12, 99);
            nickname.Size = new Size(306, 24);
            Controls.Add(nickname);
            Controls.Add(new Label { Text = "Avatar color", Location = new Point(12, 134), Size = new Size(110, 20) });
            avatarColor.DropDownStyle = ComboBoxStyle.DropDownList;
            avatarColor.Items.AddRange(new object[] { "Orange", "Blue", "Green", "Purple", "Red" });
            avatarColor.Location = new Point(124, 132);
            avatarColor.Size = new Size(194, 24);
            string[] avatarHexes = { "#E9430A", "#83B8E8", "#55B98A", "#B8A0E2", "#D87882" };
            avatarColor.SelectedIndex = Array.IndexOf(avatarHexes, settings.AvatarColorHex);
            if (avatarColor.SelectedIndex < 0) avatarColor.SelectedIndex = 0;
            Controls.Add(avatarColor);
            status.Location = new Point(12, 173);
            status.Size = new Size(260, 20);
            Controls.Add(status);
            var avatarBrowse = new Button { Text = "Avatar...", Location = new Point(326, 131), Size = new Size(112, 27) };
            avatarBrowse.Click += delegate {
                using (var picker = new OpenFileDialog())
                {
                    picker.Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp";
                    if (picker.ShowDialog(this) == DialogResult.OK) avatarSource = picker.FileName;
                }
            };
            Controls.Add(avatarBrowse);
            var finish = new Button { Text = "Save", Location = new Point(326, 166), Size = new Size(112, 27), Tag = "primary" };
            finish.Click += delegate
            {
                if (!GameInstallation.IsValid(gamePath.Text.Trim())) { status.Text = "Game not found"; return; }
                string nick = nickname.Text.Trim();
                if (nick.Length == 0 || Encoding.UTF8.GetByteCount(nick) > 24) { status.Text = "Invalid nickname"; return; }
                settings.GamePath = gamePath.Text.Trim();
                settings.Nickname = nick;
                settings.AvatarColorHex = avatarHexes[avatarColor.SelectedIndex];
                settings.SetupComplete = true;
                try {
                    Installer.Install(settings.GamePath);
                    if (!string.IsNullOrEmpty(avatarSource)) AvatarStore.Import(avatarSource);
                    settings.Save(); DialogResult = DialogResult.OK; Close();
                }
                catch (Exception ex) { status.Text = "Error: " + ex.Message; }
            };
            Controls.Add(finish);
            AcceptButton = finish;
            LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
        }
    }
}
