using System.Drawing;
using System.Windows.Forms;

namespace LegacyMP
{
    internal sealed class ChangelogForm : Form
    {
        internal ChangelogForm(LauncherSettings settings)
        {
            Text = "LegacyMP Changelog";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(340, 210);
            var notes = new TextBox {
                Location = new Point(12, 12), Size = new Size(316, 154),
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                Text = "0.9.0 Preview  2026-11-25\r\n" +
                    "Build and source package\r\n" +
                    "Version and author metadata\r\n\r\n" +
                    "0.5.0-test  2026-11-25\r\n" +
                    "Invites and room validation\r\n" +
                    "Shared host spawn and checkpoint stages\r\n" +
                    "Ghost mode and session snapshot\r\n\r\n" +
                    "0.4.0  2026-11-23\r\n" +
                    "Remote spawn and traffic fixes\r\n" +
                    "Shared marker and group teleport\r\n" +
                    "Convoys and room checkpoints\r\n" +
                    "Light/Dark in-game app\r\n" +
                    "Remote vehicle opacity\r\n" +
                    "Profile and diagnostics\r\n" +
                    "Vehicle recovery control\r\n\r\n" +
                    "Collision damage across clients remains limited."
            };
            Controls.Add(notes);
            var close = new Button { Text = "Close", Location = new Point(250, 175),
                Size = new Size(78, 27), DialogResult = DialogResult.OK };
            Controls.Add(close);
            AcceptButton = close;
            LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
        }
    }
}
