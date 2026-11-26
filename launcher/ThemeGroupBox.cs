using System.Drawing;
using System.Windows.Forms;

namespace LegacyMP
{
    internal sealed class ThemeGroupBox : GroupBox
    {
        internal bool Dark { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!Dark)
            {
                base.OnPaint(e);
                return;
            }

            e.Graphics.Clear(BackColor);
            int captionWidth = TextRenderer.MeasureText(e.Graphics, Text, Font).Width;
            int captionTop = (Font.Height + 1) / 2;
            int borderTop = Font.Height / 2;
            using (var border = new Pen(Color.FromArgb(70, 70, 70)))
            {
                e.Graphics.DrawLine(border, 1, borderTop, 8, borderTop);
                e.Graphics.DrawLine(border, 13 + captionWidth, borderTop, Width - 2, borderTop);
                e.Graphics.DrawLine(border, 1, borderTop, 1, Height - 2);
                e.Graphics.DrawLine(border, Width - 2, borderTop, Width - 2, Height - 2);
                e.Graphics.DrawLine(border, 1, Height - 2, Width - 2, Height - 2);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, new Point(9, captionTop - Font.Height / 2), ForeColor,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }
}
