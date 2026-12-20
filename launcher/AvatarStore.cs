using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace LegacyMP;

internal static class AvatarStore
{
	internal static string FilePath => Path.Combine(LegacyPaths.DataDirectory, "avatar.png");

	internal static void Import(string source)
	{
		using Image image = Image.FromFile(source);
		using Bitmap bitmap = new Bitmap(128, 128);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.Clear(Color.Transparent);
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		double num = Math.Max(128.0 / (double)image.Width, 128.0 / (double)image.Height);
		int num2 = (int)Math.Ceiling((double)image.Width * num);
		int num3 = (int)Math.Ceiling((double)image.Height * num);
		graphics.DrawImage(image, (128 - num2) / 2, (128 - num3) / 2, num2, num3);
		string text = FilePath + ".tmp";
		bitmap.Save(text, ImageFormat.Png);
		File.Copy(text, FilePath, overwrite: true);
		File.Delete(text);
	}

	internal static Image Load()
	{
		if (!File.Exists(FilePath))
		{
			return null;
		}
		using Image original = Image.FromFile(FilePath);
		return new Bitmap(original);
	}
}
