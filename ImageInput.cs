using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ColoringA4
{
    internal static class ImageInput
    {
        private const int MaxEdge = 2300;
        private const int ExifOrientation = 0x0112;

        internal static Bitmap Open(string path)
        {
            using (var stream = File.OpenRead(path))
            using (Image image = Image.FromStream(stream, true, true))
            {
                ApplyOrientation(image);
                return Fit(image);
            }
        }

        // Returns null when the clipboard holds no picture.
        internal static Bitmap FromClipboard()
        {
            // Browsers also publish a PNG stream, which keeps transparency that
            // the plain clipboard bitmap loses.
            var png = System.Windows.Forms.Clipboard.GetData("PNG") as MemoryStream;
            if (png != null)
            {
                using (png)
                using (Image image = Image.FromStream(png))
                    return Fit(image);
            }
            using (Image image = System.Windows.Forms.Clipboard.GetImage())
                return image == null ? null : Fit(image);
        }

        private static Bitmap Fit(Image image)
        {
            double scale = Math.Min(1.0, (double)MaxEdge / Math.Max(image.Width, image.Height));
            int width = Math.Max(1, (int)Math.Round(image.Width * scale));
            int height = Math.Max(1, (int)Math.Round(image.Height * scale));
            return Flatten(image, width, height);
        }

        internal static byte[] ReadBgr(Bitmap image, int width, int height, CancellationToken token)
        {
            if (image.Width == width && image.Height == height && image.PixelFormat == PixelFormat.Format24bppRgb)
                return CopyRows(image, token);

            using (Bitmap flattened = Flatten(image, width, height))
                return CopyRows(flattened, token);
        }

        internal static bool IsLineArt(Bitmap image)
        {
            // Inspect the full image so a small colored accent cannot be mistaken for
            // black ink. Photos with a white background still require a mostly white
            // page and a small population of near-black strokes to take this path.
            int pixels = image.Width * image.Height;
            int allowedColor = Math.Max(1, pixels / 500);
            int colored = 0;
            int white = 0;
            int dark = 0;
            var scan = new byte[image.Width * 3];
            BitmapData data = image.LockBits(new Rectangle(Point.Empty, image.Size),
                ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                for (int row = 0; row < image.Height; row++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, row * data.Stride), scan, 0, scan.Length);
                    for (int offset = 0; offset < scan.Length; offset += 3)
                    {
                        int low = Math.Min(Math.Min(scan[offset], scan[offset + 1]), scan[offset + 2]);
                        int high = Math.Max(Math.Max(scan[offset], scan[offset + 1]), scan[offset + 2]);
                        if (high - low > 10 && ++colored > allowedColor)
                            return false;
                        if (low >= 246)
                            white++;
                        if (high <= 110)
                            dark++;
                    }
                }
                return white >= pixels * 3 / 4 && dark >= Math.Max(1, pixels / 500) && dark <= pixels / 5;
            }
            finally
            {
                image.UnlockBits(data);
            }
        }

        private static byte[] CopyRows(Bitmap image, CancellationToken token)
        {
            int rowLength = image.Width * 3;
            var color = new byte[rowLength * image.Height];
            BitmapData data = image.LockBits(new Rectangle(Point.Empty, image.Size),
                ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                for (int row = 0; row < image.Height; row++)
                {
                    token.ThrowIfCancellationRequested();
                    Marshal.Copy(IntPtr.Add(data.Scan0, row * data.Stride), color, row * rowLength, rowLength);
                }
                return color;
            }
            finally
            {
                image.UnlockBits(data);
            }
        }

        private static Bitmap Flatten(Image image, int width, int height)
        {
            var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                using (var attributes = new ImageAttributes())
                {
                    graphics.Clear(Color.White);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    attributes.SetWrapMode(WrapMode.TileFlipXY);
                    graphics.DrawImage(image, new Rectangle(0, 0, width, height),
                        0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
                }
                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        private static void ApplyOrientation(Image image)
        {
            if (Array.IndexOf(image.PropertyIdList, ExifOrientation) < 0)
                return;
            byte[] value = image.GetPropertyItem(ExifOrientation).Value;
            if (value == null || value.Length < 2)
                return;

            int firstByte = value[0];
            int orientation = firstByte == 0 ? value[1] : firstByte;
            switch (orientation)
            {
                case 2: image.RotateFlip(RotateFlipType.RotateNoneFlipX); break;
                case 3: image.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
                case 4: image.RotateFlip(RotateFlipType.Rotate180FlipX); break;
                case 5: image.RotateFlip(RotateFlipType.Rotate90FlipX); break;
                case 6: image.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
                case 7: image.RotateFlip(RotateFlipType.Rotate270FlipX); break;
                case 8: image.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
            }
        }
    }
}
