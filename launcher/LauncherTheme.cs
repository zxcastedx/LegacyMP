using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LegacyMP;

internal static class LauncherTheme
{
	private static Color Blend(Color baseColor, Color accent, double strength)
	{
		return Color.FromArgb((int)((double)(int)baseColor.R * (1.0 - strength) + (double)(int)accent.R * strength), (int)((double)(int)baseColor.G * (1.0 - strength) + (double)(int)accent.G * strength), (int)((double)(int)baseColor.B * (1.0 - strength) + (double)(int)accent.B * strength));
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

	internal static void Apply(Form form, string theme, string accentHex = "#E9430A")
	{
		bool flag = theme == "Dark";
		Color accent = ColorTranslator.FromHtml(accentHex);
		Color color = (flag ? ColorTranslator.FromHtml("#0f0f0f") : Color.White);
		Color color2 = (flag ? Color.FromArgb(235, 235, 235) : Color.Black);
		Color input = (flag ? Color.FromArgb(27, 27, 27) : Color.White);
		ApplyControls(form, flag, color, color2, input, accent);
		form.BackColor = color;
		form.ForeColor = color2;
		SetTitleBar(form, flag);
		form.Invalidate(invalidateChildren: true);
	}

	private static void SetTitleBar(Form form, bool dark)
	{
		try
		{
			int value = (dark ? 1 : 0);
			if (DwmSetWindowAttribute(form.Handle, 20, ref value, 4) != 0)
			{
				DwmSetWindowAttribute(form.Handle, 19, ref value, 4);
			}
		}
		catch (DllNotFoundException)
		{
		}
		catch (EntryPointNotFoundException)
		{
		}
	}

	private static void ApplyControls(Control parent, bool dark, Color background, Color foreground, Color input, Color accent)
	{
		foreach (Control control in parent.Controls)
		{
			ApplyControls(control, dark, background, foreground, input, accent);
			if (control is Button)
			{
				Button button = (Button)control;
				if (dark)
				{
					bool flag = button.Tag as string == "primary";
					button.FlatStyle = FlatStyle.Flat;
					button.UseVisualStyleBackColor = false;
					button.BackColor = (flag ? accent : Color.FromArgb(34, 34, 34));
					button.ForeColor = foreground;
					button.FlatAppearance.BorderSize = 1;
					button.FlatAppearance.BorderColor = (flag ? accent : Color.FromArgb(66, 66, 66));
					button.FlatAppearance.MouseOverBackColor = (flag ? Blend(accent, Color.White, 0.18) : Blend(Color.FromArgb(34, 34, 34), accent, 0.22));
					button.FlatAppearance.MouseDownBackColor = (flag ? Blend(accent, Color.Black, 0.18) : Blend(Color.FromArgb(34, 34, 34), accent, 0.35));
				}
				else
				{
					button.FlatStyle = FlatStyle.Flat;
					button.FlatAppearance.BorderSize = 1;
					button.FlatAppearance.BorderColor = Color.FromArgb(191, 191, 191);
					button.FlatAppearance.MouseOverBackColor = Blend(Color.White, accent, 0.16);
					button.FlatAppearance.MouseDownBackColor = Blend(Color.White, accent, 0.28);
					button.BackColor = Color.White;
					button.ForeColor = SystemColors.ControlText;
					button.UseVisualStyleBackColor = false;
				}
			}
			else if (control is TextBox || control is NumericUpDown || control is ComboBox)
			{
				control.BackColor = input;
				control.ForeColor = foreground;
				if (control is TextBox textBox)
				{
					textBox.BorderStyle = ((!dark) ? BorderStyle.Fixed3D : BorderStyle.None);
				}
			}
			else if (control is GroupBox)
			{
				control.BackColor = background;
				control.ForeColor = accent;
				if (control is ThemeGroupBox themeGroupBox)
				{
					themeGroupBox.Dark = dark;
				}
				control.Invalidate();
			}
			else if (control is StatusStrip)
			{
				control.BackColor = background;
				control.ForeColor = foreground;
				foreach (ToolStripItem item in ((StatusStrip)control).Items)
				{
					item.ForeColor = foreground;
				}
			}
			else
			{
				control.BackColor = background;
				control.ForeColor = foreground;
			}
		}
	}
}
