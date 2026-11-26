using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace LegacyMP
{
    internal sealed class ProfileForm : Form
    {
        internal ProfileForm(LauncherSettings settings)
        {
            Text = "LegacyMP Profile";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(310, 211);

            string nickname = settings.Nickname ?? "Player";
            var avatar = new Label {
                Text = nickname.Length > 0 ? nickname.Substring(0, 1).ToUpperInvariant() : "P",
                Location = new Point(14, 15), Size = new Size(56, 56),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(Font.FontFamily, 23, FontStyle.Bold), Tag = "accent"
            };
            var avatarImage = new PictureBox { Location = new Point(14, 15), Size = new Size(56, 56), SizeMode = PictureBoxSizeMode.Zoom };
            try { avatarImage.Image = AvatarStore.Load(); } catch { }
            Controls.Add(avatarImage);
            avatarImage.Visible = avatarImage.Image != null;
            Controls.Add(avatar);
            avatar.Visible = avatarImage.Image == null;
            Controls.Add(new Label { Text = nickname, Location = new Point(83, 17),
                Size = new Size(210, 26), Font = new Font(Font, FontStyle.Bold) });

            double seconds = 0, localSeconds = 0, multiplayerSeconds = 0, meters = 0;
            try
            {
                string path = Path.Combine(LegacyPaths.UserGameDirectory, @"settings\legacyMP-stats.json");
                var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
                if (data != null)
                {
                    object value;
                    if (data.TryGetValue("totalSeconds", out value)) seconds = Convert.ToDouble(value);
                    if (data.TryGetValue("localSeconds", out value)) localSeconds = Convert.ToDouble(value);
                    else localSeconds = seconds;
                    if (data.TryGetValue("multiplayerSeconds", out value)) multiplayerSeconds = Convert.ToDouble(value);
                    if (data.TryGetValue("totalMeters", out value)) meters = Convert.ToDouble(value);
                }
            }
            catch { }
            if (seconds < 0 || seconds > 1000000000 || double.IsNaN(seconds) || double.IsInfinity(seconds)) seconds = 0;
            if (localSeconds < 0 || localSeconds > 1000000000 || double.IsNaN(localSeconds) || double.IsInfinity(localSeconds)) localSeconds = 0;
            if (multiplayerSeconds < 0 || multiplayerSeconds > 1000000000 || double.IsNaN(multiplayerSeconds) || double.IsInfinity(multiplayerSeconds)) multiplayerSeconds = 0;
            if (meters < 0 || meters > 1000000000000 || double.IsNaN(meters) || double.IsInfinity(meters)) meters = 0;
            Controls.Add(new Label { Text = "Local: " + TimeSpan.FromSeconds(localSeconds).ToString(@"d\.hh\:mm"),
                Location = new Point(83, 48), Size = new Size(210, 24) });
            Controls.Add(new Label { Text = "Multiplayer: " + TimeSpan.FromSeconds(multiplayerSeconds).ToString(@"d\.hh\:mm"),
                Location = new Point(83, 76), Size = new Size(210, 24) });
            Controls.Add(new Label { Text = "Distance: " + (meters / 1000).ToString("0.0") + " km",
                Location = new Point(83, 104), Size = new Size(210, 24) });
            var color = new Button { Text = "Avatar color", Location = new Point(83, 140),
                Size = new Size(112, 27) };
            color.Click += delegate {
                using (var picker = new ColorDialog())
                {
                    picker.Color = ColorTranslator.FromHtml(settings.AvatarColorHex);
                    if (picker.ShowDialog(this) == DialogResult.OK)
                    {
                        settings.AvatarColorHex = string.Format("#{0:X2}{1:X2}{2:X2}",
                            picker.Color.R, picker.Color.G, picker.Color.B);
                        settings.Save();
                        avatar.BackColor = picker.Color;
                    }
                }
            };
            Controls.Add(color);
            var chooseAvatar = new Button { Text = "Avatar...", Location = new Point(83, 173),
                Size = new Size(112, 27) };
            chooseAvatar.Click += delegate {
                using (var picker = new OpenFileDialog())
                {
                    picker.Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp";
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        AvatarStore.Import(picker.FileName);
                        if (avatarImage.Image != null) avatarImage.Image.Dispose();
                        avatarImage.Image = AvatarStore.Load();
                        avatarImage.Visible = avatarImage.Image != null;
                        avatar.Visible = !avatarImage.Visible;
                    }
                    catch (Exception ex) { MessageBox.Show(this, "Error: " + ex.Message, "LegacyMP"); }
                }
            };
            Controls.Add(chooseAvatar);
            var close = new Button { Text = "Close", Location = new Point(218, 173),
                Size = new Size(78, 27), DialogResult = DialogResult.OK };
            Controls.Add(close);
            AcceptButton = close;
            LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
            avatar.BackColor = ColorTranslator.FromHtml(settings.AvatarColorHex);
            avatar.ForeColor = Color.White;
        }
    }
}
