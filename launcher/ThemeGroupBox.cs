using System.Drawing;
using System.Windows.Forms;

namespace LegacyMP;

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
		int num = TextRenderer.MeasureText(e.Graphics, Text, Font).Width;
		int num2 = (Font.Height + 1) / 2;
		int num3 = Font.Height / 2;
		using (Pen pen = new Pen(Color.FromArgb(70, 70, 70)))
		{
			e.Graphics.DrawLine(pen, 1, num3, 8, num3);
			e.Graphics.DrawLine(pen, 13 + num, num3, Width - 2, num3);
			e.Graphics.DrawLine(pen, 1, num3, 1, Height - 2);
			e.Graphics.DrawLine(pen, Width - 2, num3, Width - 2, Height - 2);
			e.Graphics.DrawLine(pen, 1, Height - 2, Width - 2, Height - 2);
		}
		TextRenderer.DrawText(e.Graphics, Text, Font, new Point(9, num2 - Font.Height / 2), ForeColor, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
	}
}
