using System.Drawing;
using System.Windows.Forms;

namespace LegacyMP;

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
		TextBox value = new TextBox
		{
			Location = new Point(12, 12),
			Size = new Size(316, 154),
			Multiline = true,
			ReadOnly = true,
			ScrollBars = ScrollBars.Vertical,
			Text = "0.9.1  2026-12-20\r\nRecovered Launcher source layout\r\nUnified application version metadata\r\nNetwork Core development package\r\n\r\nLegacy gameplay and session features remain available. The new Network Core is not yet connected to the active game-session flow."
		};
		Controls.Add(value);
		Button button = new Button
		{
			Text = "Close",
			Location = new Point(250, 175),
			Size = new Size(78, 27),
			DialogResult = DialogResult.OK
		};
		Controls.Add(button);
		AcceptButton = button;
		LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
	}
}
