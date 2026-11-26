using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace LegacyMP
{
    internal static class AvatarStore
    {
        internal static string FilePath { get { return Path.Combine(LegacyPaths.DataDirectory, "avatar.png"); } }

        internal static void Import(string source)
        {
            using (var original = Image.FromFile(source))
            using (var image = new Bitmap(128, 128))
            using (var graphics = Graphics.FromImage(image))
            {
                graphics.Clear(Color.Transparent);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                double scale = Math.Max(128.0 / original.Width, 128.0 / original.Height);
                int width = (int)Math.Ceiling(original.Width * scale);
                int height = (int)Math.Ceiling(original.Height * scale);
                graphics.DrawImage(original, (128 - width) / 2, (128 - height) / 2, width, height);
                string temp = FilePath + ".tmp";
                image.Save(temp, ImageFormat.Png);
                File.Copy(temp, FilePath, true);
                File.Delete(temp);
            }
        }

        internal static Image Load()
        {
            if (!File.Exists(FilePath)) return null;
            using (var file = Image.FromFile(FilePath)) return new Bitmap(file);
        }
    }
}
