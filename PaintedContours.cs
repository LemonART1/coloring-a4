using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace ColoringA4
{
    internal static class PaintedContours
    {
        private const int MaximumSide = 1280;
        private const int DirectionBits = 6;
        private const int HorizontalNormal = 32;
        private const int NegativeDiagonal = 16;
        private const int InterpolationMask = 15;
        private const int CertifiedColor = 16384;
        private const int CertifiedTone = 32768;
        private const int GradientStrengthMask = 255;

        internal static Bitmap Convert(Bitmap source, int detail, CancellationToken token)
        {
            if (source == null)
                throw new ArgumentNullException("source");

            token.ThrowIfCancellationRequested();
            int level = Math.Max(0, Math.Min(100, detail));
            double scale = Math.Min(1.0, (double)MaximumSide / Math.Max(source.Width, source.Height));
            int width = Math.Max(1, (int)Math.Round(source.Width * scale));
            int height = Math.Max(1, (int)Math.Round(source.Height * scale));
            int longest = Math.Max(width, height);
            byte[] input = ImageInput.ReadBgr(source, width, height, token);
            byte[] fine = Smooth(input, width, height, 2.1, token);
            byte[] coarse = Smooth(input, width, height, 4.5, token);
            int sampleRadius = longest < 600 ? 2 : 3;
            ushort[] gradients = FindBoundaries(fine, coarse, width, height, sampleRadius, level, token);
            int strong = 55 - 27 * level / 100;
            int weak = Math.Max(6, 13 - level / 9);
            int minimumLength = Math.Max(7, longest / (33 + level / 2));
            byte[] candidates = Thin(gradients, width, height, weak, token);
            int tonalExtent = Math.Max(12, longest * (100 - level) / 380);
            byte[] lines = Connect(candidates, gradients, width, height, strong, minimumLength, tonalExtent, token);
            return ToBitmap(lines, width, height, token);
        }

        private static byte[] Smooth(byte[] guide, int width, int height, double radius, CancellationToken token)
        {
            var filtered = (byte[])guide.Clone();
            var weights = new int[766];
            for (int contrast = 0; contrast < weights.Length; contrast++)
                weights[contrast] = (int)Math.Round(256 *
                    Math.Exp(-Math.Sqrt(2.0) / radius - contrast / 65.0));

            // Finish each row and column in both directions. Color steps in the
            // guide reduce blending at shape boundaries, independent of scan order.
            for (int pass = 0; pass < 2; pass++)
            {
                int stride = width * 3;
                for (int row = 0; row < height; row++)
                {
                    token.ThrowIfCancellationRequested();
                    FilterLine(guide, filtered, weights, row * stride, 3, width);
                }
                for (int column = 0; column < width; column++)
                {
                    token.ThrowIfCancellationRequested();
                    FilterLine(guide, filtered, weights, column * 3, stride, height);
                }
            }
            return filtered;
        }

        private static void FilterLine(byte[] guide, byte[] filtered, int[] weights, int start, int step, int count)
        {
            int end = start + (count - 1) * step;
            for (int pixel = start + step; pixel <= end; pixel += step)
                Blend(guide, filtered, weights, pixel, pixel - step);
            for (int pixel = end - step; pixel >= start; pixel -= step)
                Blend(guide, filtered, weights, pixel, pixel + step);
        }

        private static void Blend(byte[] guide, byte[] filtered, int[] weights, int pixel, int previous)
        {
            int change = Math.Abs(guide[pixel] - guide[previous]) +
                Math.Abs(guide[pixel + 1] - guide[previous + 1]) +
                Math.Abs(guide[pixel + 2] - guide[previous + 2]);
            int weight = weights[change];
            for (int channel = 0; channel < 3; channel++)
            {
                int now = filtered[pixel + channel];
                int before = filtered[previous + channel];
                filtered[pixel + channel] = (byte)(now + ((before - now) * weight + 128 >> 8));
            }
        }

        private static ushort[] FindBoundaries(byte[] fine, byte[] coarse, int width, int height,
            int radius, int level, CancellationToken token)
        {
            var result = new ushort[width * height];
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < width; x++)
                {
                    int direction;
                    int nearHue;
                    int near = Boundary(fine, width, height, x, y, 1, out direction, out nearHue);
                    if (near < 3)
                        continue;
                    int wideDirection;
                    int wideHue;
                    int wide = Boundary(coarse, width, height, x, y, radius, out wideDirection, out wideHue);
                    // Favor transitions visible at both scales. A brighter interior
                    // patch can have a sharp edge, but loses contrast after averaging.
                    int score = Math.Min(255, Math.Min(near * 3, wide * 2));
                    if ((direction & HorizontalNormal) != (wideDirection & HorizontalNormal) &&
                        (direction & InterpolationMask) < 8 && (wideDirection & InterpolationMask) < 8)
                        score = score * 3 / 4;
                    int support = 0;
                    if (wideHue >= 17 - level / 12 && nearHue >= 8 - level / 25 && wideHue * 3 >= wide)
                        support |= CertifiedColor;
                    if (wide >= 75 - 38 * level / 100 && near >= 23 - level / 8)
                        support |= CertifiedTone;
                    result[y * width + x] = (ushort)((score << DirectionBits) | direction | support);
                }
            }
            return result;
        }

        private static int Boundary(byte[] color, int width, int height, int x, int y, int reach,
            out int direction, out int chroma)
        {
            int row = y * width;
            int left = (row + Math.Max(0, x - reach)) * 3;
            int right = (row + Math.Min(width - 1, x + reach)) * 3;
            int top = (Math.Max(0, y - reach) * width + x) * 3;
            int bottom = (Math.Min(height - 1, y + reach) * width + x) * 3;
            int blueX = color[right] - color[left];
            int greenX = color[right + 1] - color[left + 1];
            int redX = color[right + 2] - color[left + 2];
            int blueY = color[bottom] - color[top];
            int greenY = color[bottom + 1] - color[top + 1];
            int redY = color[bottom + 2] - color[top + 2];
            int dx = (19 * blueX + 183 * greenX + 54 * redX) / 256;
            int dy = (19 * blueY + 183 * greenY + 54 * redY) / 256;
            int strength = Magnitude(dx, dy);
            int opponentRedX = (redX - greenX) / 2;
            int opponentRedY = (redY - greenY) / 2;
            int opponentBlueX = (2 * blueX - redX - greenX) / 4;
            int opponentBlueY = (2 * blueY - redY - greenY) / 4;
            int opponentRed = Magnitude(opponentRedX, opponentRedY);
            int opponentBlue = Magnitude(opponentBlueX, opponentBlueY);
            chroma = Math.Max(opponentRed, opponentBlue);
            int chromaStrength = chroma * 2;
            if (chromaStrength > strength)
            {
                dx = opponentRed >= opponentBlue ? opponentRedX : opponentBlueX;
                dy = opponentRed >= opponentBlue ? opponentRedY : opponentBlueY;
                strength = chromaStrength;
            }
            int absoluteX = Math.Abs(dx);
            int absoluteY = Math.Abs(dy);
            int major = Math.Max(absoluteX, absoluteY);
            int minor = Math.Min(absoluteX, absoluteY);
            int fraction = major == 0 ? 0 : (minor * InterpolationMask + major / 2) / major;
            direction = fraction | (absoluteX >= absoluteY ? HorizontalNormal : 0) |
                ((dx < 0) != (dy < 0) ? NegativeDiagonal : 0);
            return strength;
        }

        private static int Magnitude(int x, int y)
        {
            int horizontal = Math.Abs(x);
            int vertical = Math.Abs(y);
            return Math.Max(horizontal, vertical) + Math.Min(horizontal, vertical) * 3 / 8;
        }

        private static byte[] Thin(ushort[] gradients, int width, int height, int weak, CancellationToken token)
        {
            var candidates = new byte[gradients.Length];
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < width; x++)
                {
                    int point = y * width + x;
                    int packed = gradients[point];
                    int strength = packed >> DirectionBits & GradientStrengthMask;
                    if (strength < weak)
                        continue;
                    int slope = (packed & NegativeDiagonal) == 0 ? 1 : -1;
                    int deltaX = (packed & HorizontalNormal) == 0 ? 0 : 1;
                    int deltaY = 1 - deltaX;
                    int diagonalX = deltaX == 0 ? slope : 1;
                    int diagonalY = deltaX == 0 ? 1 : slope;
                    int fraction = packed & InterpolationMask;
                    int previous = InterpolateGradient(gradients, width, height, x - deltaX, y - deltaY,
                        x - diagonalX, y - diagonalY, fraction);
                    int next = InterpolateGradient(gradients, width, height, x + deltaX, y + deltaY,
                        x + diagonalX, y + diagonalY, fraction);
                    int weighted = strength * InterpolationMask;
                    if (weighted >= next && weighted > previous)
                        candidates[point] = (byte)strength;
                }
            }
            return candidates;
        }

        private static int InterpolateGradient(ushort[] gradients, int width, int height,
            int baseX, int baseY, int diagonalX, int diagonalY, int fraction)
        {
            int straight = GradientAt(gradients, width, height, baseX, baseY);
            int diagonal = GradientAt(gradients, width, height, diagonalX, diagonalY);
            return straight * (InterpolationMask - fraction) + diagonal * fraction;
        }

        private static int GradientAt(ushort[] gradients, int width, int height, int x, int y)
        {
            if (x < 0 || x >= width || y < 0 || y >= height)
                return 0;
            return gradients[y * width + x] >> DirectionBits & GradientStrengthMask;
        }

        private static byte[] Connect(byte[] candidates, ushort[] gradients, int width, int height,
            int strong, int minimumLength, int tonalExtent, CancellationToken token)
        {
            var ink = new byte[candidates.Length];
            var queue = new int[candidates.Length];
            for (int start = 0; start < candidates.Length; start++)
            {
                if ((start & 1023) == 0)
                    token.ThrowIfCancellationRequested();
                if (candidates[start] == 0)
                    continue;

                int tonal = 0;
                int chromatic = 0;
                candidates[start] = 0;
                queue[0] = start;
                int count = 1;
                int minY = height;
                int maxY = 0;
                int minX = width;
                int maxX = 0;
                for (int head = 0; head < count; head++)
                {
                    if ((head & 1023) == 0)
                        token.ThrowIfCancellationRequested();
                    int point = queue[head];
                    int row = point / width;
                    int column = point - row * width;
                    minY = Math.Min(minY, row);
                    maxY = Math.Max(maxY, row);
                    minX = Math.Min(minX, column);
                    maxX = Math.Max(maxX, column);
                    int response = gradients[point];
                    if ((response >> DirectionBits & GradientStrengthMask) >= strong)
                    {
                        if ((response & CertifiedTone) != 0)
                            tonal++;
                        if ((response & CertifiedColor) != 0)
                            chromatic++;
                    }
                    for (int y = Math.Max(row - 1, 0); y <= Math.Min(row + 1, height - 1); y++)
                    {
                        for (int x = Math.Max(column - 1, 0); x <= Math.Min(column + 1, width - 1); x++)
                        {
                            int neighbor = y * width + x;
                            int value = candidates[neighbor];
                            if (value != 0)
                            {
                                candidates[neighbor] = 0;
                                queue[count++] = neighbor;
                            }
                        }
                    }
                }
                bool supportedByColor = chromatic >= Math.Max(3, count / 6);
                bool supportedByTone = tonal >= Math.Max(4, count / 10) &&
                    Math.Max(maxX - minX, maxY - minY) >= tonalExtent;
                if (count >= minimumLength && (supportedByColor || supportedByTone))
                {
                    for (int point = 0; point < count; point++)
                        ink[queue[point]] = 255;
                }
            }
            return ink;
        }

        private static Bitmap ToBitmap(byte[] ink, int width, int height, CancellationToken token)
        {
            var image = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            try
            {
                BitmapData data = image.LockBits(new Rectangle(0, 0, width, height),
                    ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    var buffer = new byte[width * 3];
                    for (int row = 0; row < height; row++)
                    {
                        token.ThrowIfCancellationRequested();
                        for (int column = 0; column < width; column++)
                        {
                            int index = row * width + column;
                            int coverage = ink[index];
                            if (coverage == 0)
                            {
                                bool left = column > 0 && ink[index - 1] != 0;
                                bool right = column + 1 < width && ink[index + 1] != 0;
                                bool above = row > 0 && ink[index - width] != 0;
                                bool below = row + 1 < height && ink[index + width] != 0;
                                bool closeGap = left && right || above && below;
                                coverage = closeGap ? 220 : left || right || above || below ? 46 : 0;
                            }
                            buffer[column * 3] = buffer[column * 3 + 1] =
                                buffer[column * 3 + 2] = (byte)(255 - coverage);
                        }
                        Marshal.Copy(buffer, 0, IntPtr.Add(data.Scan0, row * data.Stride), buffer.Length);
                    }
                }
                finally
                {
                    image.UnlockBits(data);
                }
                return image;
            }
            catch
            {
                image.Dispose();
                throw;
            }
        }
    }
}
