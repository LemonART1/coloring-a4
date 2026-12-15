using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace ColoringA4
{
    internal static class StrokeWeight
    {
        internal static void Apply(Bitmap artwork, int thickness, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int level = Math.Max(1, Math.Min(5, thickness));
            if (level == 1)
                return;

            int width = artwork.Width;
            int height = artwork.Height;
            double radius = (level - 1) * Math.Max(width, height) / 1300.0;
            var coverage = new int[(int)Math.Ceiling(radius) + 1];
            for (int offset = 1; offset < coverage.Length; offset++)
                coverage[offset] = (int)Math.Round(256 * Math.Min(1, 1 + radius - offset));

            byte[] ink = new byte[width * height];
            byte[] horizontal = new byte[ink.Length];
            var scan = new byte[width * 3];
            BitmapData pixels = artwork.LockBits(new Rectangle(0, 0, width, height),
                ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            try
            {
                for (int y = 0; y < height; y++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Marshal.Copy(IntPtr.Add(pixels.Scan0, y * pixels.Stride), scan, 0, scan.Length);
                    int start = y * width;
                    for (int x = 0; x < width; x++)
                        ink[start + x] = (byte)(255 - scan[x * 3]);
                }

                Expand(ink, horizontal, coverage, width, height, false, cancellationToken);
                Expand(horizontal, ink, coverage, width, height, true, cancellationToken);
                for (int y = 0; y < height; y++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    int start = y * width;
                    for (int x = 0; x < width; x++)
                    {
                        byte value = (byte)(255 - ink[start + x]);
                        int pixel = x * 3;
                        scan[pixel] = scan[pixel + 1] = scan[pixel + 2] = value;
                    }
                    Marshal.Copy(scan, 0, IntPtr.Add(pixels.Scan0, y * pixels.Stride), scan.Length);
                }
            }
            finally
            {
                artwork.UnlockBits(pixels);
            }
        }

        private static void Expand(byte[] source, byte[] target, int[] coverage, int width, int height,
            bool vertical, CancellationToken cancellationToken)
        {
            int stride = vertical ? width : 1;
            int limit = vertical ? height : width;
            for (int y = 0; y < height; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int start = y * width;
                for (int x = 0; x < width; x++)
                {
                    int index = start + x;
                    int position = vertical ? y : x;
                    int best = source[index];
                    for (int offset = 1; offset < coverage.Length && best < 255; offset++)
                    {
                        int distance = offset * stride;
                        int nearby = position >= offset ? source[index - distance] : 0;
                        if (position + offset < limit)
                            nearby = Math.Max(nearby, source[index + distance]);
                        best = Math.Max(best, (nearby * coverage[offset] + 128) >> 8);
                    }
                    target[index] = (byte)best;
                }
            }
        }
    }
}
