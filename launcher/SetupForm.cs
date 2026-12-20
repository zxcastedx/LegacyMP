using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace LegacyMP;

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
		SetupForm setupForm = this;
		this.settings = settings;
		Text = "LegacyMP Setup";
		Font = SystemFonts.MessageBoxFont;
		AutoScaleMode = AutoScaleMode.Font;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterScreen;
		ClientSize = new Size(450, 205);
		Controls.Add(new Label
		{
			Text = "Game folder",
			Location = new Point(12, 15),
			Size = new Size(110, 20)
		});
		gamePath.Text = settings.GamePath;
		gamePath.Location = new Point(12, 39);
		gamePath.Size = new Size(306, 24);
		Controls.Add(gamePath);
		Button button = new Button
		{
			Text = "Browse...",
			Location = new Point(326, 37),
			Size = new Size(112, 27)
		};
		EventHandler value = (object param0, EventArgs param1) =>
		{
			using FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
			if (folderBrowserDialog.ShowDialog(this) == DialogResult.OK)
			{
				gamePath.Text = folderBrowserDialog.SelectedPath;
			}
		};
		button.Click += value;
		Controls.Add(button);
		Button button2 = new Button
		{
			Text = "Find game",
			Location = new Point(326, 70),
			Size = new Size(112, 27)
		};
		button2.Click += (object param0, EventArgs param1) =>
		{
			string[] array = GameInstallation.FindCommonInstallations();
			if (array.Length > 0)
			{
				gamePath.Text = array[0];
			}
			status.Text = ((array.Length > 0) ? ("Found: " + array.Length) : "Game not found");
		};
		Controls.Add(button2);
		Controls.Add(new Label
		{
			Text = "Nickname",
			Location = new Point(12, 75),
			Size = new Size(110, 20)
		});
		nickname.Text = settings.Nickname;
		nickname.Location = new Point(12, 99);
		nickname.Size = new Size(306, 24);
		Controls.Add(nickname);
		Controls.Add(new Label
		{
			Text = "Avatar color",
			Location = new Point(12, 134),
			Size = new Size(110, 20)
		});
		avatarColor.DropDownStyle = ComboBoxStyle.DropDownList;
		avatarColor.Items.AddRange(new object[5] { "Orange", "Blue", "Green", "Purple", "Red" });
		avatarColor.Location = new Point(124, 132);
		avatarColor.Size = new Size(194, 24);
		string[] avatarHexes = new string[5] { "#E9430A", "#83B8E8", "#55B98A", "#B8A0E2", "#D87882" };
		avatarColor.SelectedIndex = Array.IndexOf(avatarHexes, settings.AvatarColorHex);
		if (avatarColor.SelectedIndex < 0)
		{
			avatarColor.SelectedIndex = 0;
		}
		Controls.Add(avatarColor);
		status.Location = new Point(12, 173);
		status.Size = new Size(260, 20);
		Controls.Add(status);
		Button button3 = new Button
		{
			Text = "Avatar...",
			Location = new Point(326, 131),
			Size = new Size(112, 27)
		};
		button3.Click += (object param0, EventArgs param1) =>
		{
			using OpenFileDialog openFileDialog = new OpenFileDialog();
			openFileDialog.Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp";
			if (openFileDialog.ShowDialog(this) == DialogResult.OK)
			{
				avatarSource = openFileDialog.FileName;
			}
		};
		Controls.Add(button3);
		Button button4 = new Button
		{
			Text = "Save",
			Location = new Point(326, 166),
			Size = new Size(112, 27),
			Tag = "primary"
		};
		button4.Click += (object param0, EventArgs param1) =>
		{
			if (!GameInstallation.IsValid(setupForm.gamePath.Text.Trim()))
			{
				setupForm.status.Text = "Game not found";
			}
			else
			{
				string text = setupForm.nickname.Text.Trim();
				if (text.Length != 0 && Encoding.UTF8.GetByteCount(text) <= 24)
				{
					settings.GamePath = setupForm.gamePath.Text.Trim();
					settings.Nickname = text;
					settings.AvatarColorHex = avatarHexes[setupForm.avatarColor.SelectedIndex];
					settings.SetupComplete = true;
					try
					{
						Installer.Install(settings.GamePath);
						if (!string.IsNullOrEmpty(setupForm.avatarSource))
						{
							AvatarStore.Import(setupForm.avatarSource);
						}
						settings.Save();
						setupForm.DialogResult = DialogResult.OK;
						setupForm.Close();
						return;
					}
					catch (Exception ex)
					{
						setupForm.status.Text = "Error: " + ex.Message;
						return;
					}
				}
				setupForm.status.Text = "Invalid nickname";
			}
		};
		Controls.Add(button4);
		AcceptButton = button4;
		LauncherTheme.Apply(this, settings.Theme, settings.AccentHex);
	}
}
