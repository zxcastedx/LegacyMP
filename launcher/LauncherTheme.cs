using System.Drawing;
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LegacyMP
{
    internal static class LauncherTheme
    {
        private static Color Blend(Color baseColor, Color accent, double strength)
        {
            return Color.FromArgb(
                (int)(baseColor.R * (1 - strength) + accent.R * strength),
                (int)(baseColor.G * (1 - strength) + accent.G * strength),
                (int)(baseColor.B * (1 - strength) + accent.B * strength));
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        internal static void Apply(Form form, string theme, string accentHex = "#E9430A")
        {
            bool dark = theme == "Dark";
            Color accent = ColorTranslator.FromHtml(accentHex);
            Color background = dark ? ColorTranslator.FromHtml("#0f0f0f") : Color.White;
            Color foreground = dark ? Color.FromArgb(235, 235, 235) : Color.Black;
            Color input = dark ? Color.FromArgb(27, 27, 27) : Color.White;
            ApplyControls(form, dark, background, foreground, input, accent);
            form.BackColor = background;
            form.ForeColor = foreground;
            SetTitleBar(form, dark);
            form.Invalidate(true);
        }

        private static void SetTitleBar(Form form, bool dark)
        {
            try
            {
                int enabled = dark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        private static void ApplyControls(Control parent, bool dark, Color background, Color foreground, Color input, Color accent)
        {
            foreach (Control control in parent.Controls)
            {
                ApplyControls(control, dark, background, foreground, input, accent);
                if (control is Button)
                {
                    var button = (Button)control;
                    if (dark)
                    {
                        bool primary = (button.Tag as string) == "primary";
                        button.FlatStyle = FlatStyle.Flat;
                        button.UseVisualStyleBackColor = false;
                        button.BackColor = primary ? accent : Color.FromArgb(34, 34, 34);
                        button.ForeColor = foreground;
                        button.FlatAppearance.BorderSize = 1;
                        button.FlatAppearance.BorderColor = primary ? accent : Color.FromArgb(66, 66, 66);
                        button.FlatAppearance.MouseOverBackColor = primary ? Blend(accent, Color.White, 0.18) : Blend(Color.FromArgb(34, 34, 34), accent, 0.22);
                        button.FlatAppearance.MouseDownBackColor = primary ? Blend(accent, Color.Black, 0.18) : Blend(Color.FromArgb(34, 34, 34), accent, 0.35);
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
                    var textBox = control as TextBox;
                    if (textBox != null) textBox.BorderStyle = dark ? BorderStyle.None : BorderStyle.Fixed3D;
                }
                else if (control is GroupBox)
                {
                    control.BackColor = background;
                    control.ForeColor = accent;
                    var group = control as ThemeGroupBox;
                    if (group != null) group.Dark = dark;
                    control.Invalidate();
                }
                else if (control is StatusStrip)
                {
                    control.BackColor = background;
                    control.ForeColor = foreground;
                    foreach (ToolStripItem item in ((StatusStrip)control).Items) item.ForeColor = foreground;
                }
                else
                {
                    control.BackColor = background;
                    control.ForeColor = foreground;
                }
            }
        }
    }
}
