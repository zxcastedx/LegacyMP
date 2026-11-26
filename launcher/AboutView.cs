using System.Drawing;
using System.Windows.Forms;

namespace LegacyMP
{
    internal static class AboutView
    {
        internal static Panel Create()
        {
            var panel = new Panel { Location = new Point(12, 130), Size = new Size(456, 390) };
            var title = new Label { Text = "LEGACYMP", Location = new Point(10, 4),
                Size = new Size(430, 29), Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 16, FontStyle.Bold) };
            panel.Controls.Add(title);
            panel.Controls.Add(new Label {
                Text = "LegacyMP is an independent multiplayer project for BeamNG.drive 0.14. " +
                    "Created for those who still appreciate older versions of the game and want to share the experience with other players.",
                Location = new Point(10, 38), Size = new Size(426, 57)
            });
            panel.Controls.Add(new Label { Text = "PROJECT", Location = new Point(10, 103),
                Size = new Size(426, 20), Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold) });
            panel.Controls.Add(new Label { Text = "Target version: BeamNG.drive 0.14.0.5.7782",
                Location = new Point(10, 125), Size = new Size(426, 22) });
            panel.Controls.Add(new Label { Text = "CREATED BY", Location = new Point(10, 155),
                Size = new Size(426, 20), Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold) });
            panel.Controls.Add(new Label { Text = "zxcastedx",
                Location = new Point(10, 178), Size = new Size(426, 20) });
            panel.Controls.Add(new Label {
                Text = "Concept, development and continued work on LegacyMP.\n" +
                    "Special thanks to everyone who took part in testing, contributed to development and supported the project.\n" +
                    "And, of course, to those who inspired this project in the first place.",
                Location = new Point(10, 210), Size = new Size(426, 80)
            });
            panel.Controls.Add(new Label {
                Text = "An independent project. Built with passion for the legacy generation of BeamNG.drive.  2026",
                Location = new Point(10, 310), Size = new Size(426, 45)
            });
            return panel;
        }
    }
}
