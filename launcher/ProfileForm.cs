using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace LegacyMP;

internal sealed class ProfileForm : Form
{
	internal ProfileForm(LauncherSettings settings)
	{
		ProfileForm owner = this;
		Text = "LegacyMP Profile";
		Font = SystemFonts.MessageBoxFont;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterParent;
		ClientSize = new Size(310, 211);
		string text = settings.Nickname ?? "Player";
		Label avatar = new Label
		{
			Text = ((text.Length > 0) ? text.Substring(0, 1).ToUpperInvariant() : "P"),
			Location = new Point(14, 15),
			Size = new Size(56, 56),
			TextAlign = ContentAlignment.MiddleCenter,
			Font = new Font(Font.FontFamily, 23f, FontStyle.Bold),
			Tag = "accent"
		};
		PictureBox avatarImage = new PictureBox
		{
			Location = new Point(14, 15),
			Size = new Size(56, 56),
			SizeMode = PictureBoxSizeMode.Zoom
		};
		try
		{
			avatarImage.Image = AvatarStore.Load();
		}
		catch
		{
		}
		Controls.Add(avatarImage);
		avatarImage.Visible = avatarImage.Image != null;
		Controls.Add(avatar);
		avatar.Visible = avatarImage.Image == null;
		Controls.Add(new Label
		{
			Text = text,
			Location = new Point(83, 17),
			Size = new Size(210, 26),
			Font = new Font(Font, FontStyle.Bold)
		});
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		double num4 = 0.0;
		try
		{
			string path = Path.Combine(LegacyPaths.UserGameDirectory, "settings\\legacyMP-stats.json");
			Dictionary<string, object> dictionary = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
			if (dictionary != null)
			{
				if (dictionary.TryGetValue("totalSeconds", out var value))
				{
					num = Convert.ToDouble(value);
				}
				num2 = ((!dictionary.TryGetValue("localSeconds", out value)) ? num : Convert.ToDouble(value));
				if (dictionary.TryGetValue("multiplayerSeconds", out value))
				{
					num3 = Convert.ToDouble(value);
				}
				if (dictionary.TryGetValue("totalMeters", out value))
				{
					num4 = Convert.ToDouble(value);
				}
			}
		}
		catch
		{
		}
		if (num < 0.0 || num > 1000000000.0 || double.IsNaN(num) || double.IsInfinity(num))
		{
			num = 0.0;
		}
		if (num2 < 0.0 || num2 > 1000000000.0 || double.IsNaN(num2) || double.IsInfinity(num2))
		{
			num2 = 0.0;
		}
		if (num3 < 0.0 || num3 > 1000000000.0 || double.IsNaN(num3) || double.IsInfinity(num3))
		{
			num3 = 0.0;
		}
		if (num4 < 0.0 || num4 > 1000000000000.0 || double.IsNaN(num4) || double.IsInfinity(num4))
		{
			num4 = 0.0;
		}
		Controls.Add(new Label
		{
			Text = "Local: " + TimeSpan.FromSeconds(num2).ToString("d\\.hh\\:mm"),
			Location = new Point(83, 48),
			Size = new Size(210, 24)
		});
		Controls.Add(new Label
		{
			Text = "Multiplayer: " + TimeSpan.FromSeconds(num3).ToString("d\\.hh\\:mm"),
			Location = new Point(83, 76),
			Size = new Size(210, 24)
		});
		Controls.Add(new Label
		{
			Text = "Distance: " + (num4 / 1000.0).ToString("0.0") + " km",
			Location = new Point(83, 104),
			Size = new Size(210, 24)
		});
		Button button = new Button
		{
			Text = "Avatar color",
			Location = new Point(83, 140),
			Size = new Size(112, 27)
		};
		button.Click += (object param0, EventArgs param1) =>
		{
			using ColorDialog colorDialog = new ColorDialog();
			colorDialog.Color = ColorTranslator.FromHtml(settings.AvatarColorHex);
			if (colorDialog.ShowDialog(owner) == DialogResult.OK)
			{
				settings.AvatarColorHex = $"#{colorDialog.Color.R:X2}{colorDialog.Color.G:X2}{colorDialog.Color.B:X2}";
				settings.Save();
				avatar.BackColor = colorDialog.Color;
			}
		};
		Controls.Add(button);
		Button button2 = new Button
		{
			Text = "Avatar...",
			Location = new Point(83, 173),
			Size = new Size(112, 27)
		};
		button2.Click += (object param0, EventArgs param1) =>
		{
			using OpenFileDialog openFileDialog = new OpenFileDialog();
			openFileDialog.Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp";
			if (openFileDialog.ShowDialog(owner) != DialogResult.OK)
			{
				return;
			}
			try
			{
				AvatarStore.Import(openFileDialog.FileName);
				if (avatarImage.Image != null)
				{
					avatarImage.Image.Dispose();
				}
				avatarImage.Image = AvatarStore.Load();
				avatarImage.Visible = avatarImage.Image != null;
				avatar.Visible = !avatarImage.Visible;
			}
			catch (Exception ex)
			{
				MessageBox.Show(owner, "Error: " + ex.Message, "LegacyMP");
			}
		};
		Controls.Add(button2);
		Button button3 = new Button
		{
			Text = "Close",
			Location = new Point(218, 173),
			Size = new Size(78, 27),
			DialogResult = DialogResult.OK
		};
		Controls.Add(button3);
		AcceptButton = button3;
		LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
		avatar.BackColor = ColorTranslator.FromHtml(settings.AvatarColorHex);
		avatar.ForeColor = Color.White;
	}
}
