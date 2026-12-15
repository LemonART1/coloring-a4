using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;

namespace ColoringA4
{
    internal static class ContourProcessor
    {
        private const int MaximumSide = 2300;
        private static readonly int[] NormalX = { 1, 1, 0, -1 };
        private static readonly int[] NormalY = { 0, 1, 1, 1 };

        internal static Bitmap Convert(Bitmap source, int detail, CancellationToken cancellationToken)
        {
            if (source == null)
                throw new ArgumentNullException("source");

            cancellationToken.ThrowIfCancellationRequested();
            double scale = Math.Min(1.0, (double)MaximumSide / Math.Max(source.Width, source.Height));
            int width = Math.Max(1, (int)Math.Round(source.Width * scale));
            int height = Math.Max(1, (int)Math.Round(source.Height * scale));
            int workingSide = Math.Max(width, height);
            int level = Math.Max(0, Math.Min(100, detail));
            int smoothing = workingSide >= 400 ? 2 : 1;
            int strong = 44 - 32 * level / 100;
            int weak = 19 - 13 * level / 100;

            byte[] color = ImageInput.ReadBgr(source, width, height, cancellationToken);
            byte[] originalLuma = Luminance(color, width, cancellationToken);
            Smooth(color, width, height, smoothing, cancellationToken);
            byte[] smoothLuma = Luminance(color, width, cancellationToken);

            var edges = new ushort[width * height];
            var ridges = new ushort[edges.Length];
            FindSignals(color, originalLuma, smoothLuma, edges, ridges,
                width, height, smoothing + 1, cancellationToken);
            byte[] candidates = ThinSignals(edges, ridges, width, height, smoothing + 1,
                strong, weak, cancellationToken);
            int minimumLength = Math.Max(5, workingSide / (52 + level));
            byte[] ink = KeepLines(candidates, width, height, strong, weak, minimumLength, cancellationToken);
            int softEdge = 50 + workingSide * 75 / MaximumSide;
            return WriteContours(ink, width, height, softEdge, cancellationToken);
        }

        private static byte[] Luminance(byte[] color, int width, CancellationToken token)
        {
            var result = new byte[color.Length / 3];
            for (int start = 0; start < result.Length; start += width)
            {
                token.ThrowIfCancellationRequested();
                int input = start * 3;
                for (int x = start; x < start + width; x++, input += 3)
                    result[x] = (byte)((19 * color[input] + 183 * color[input + 1] + 54 * color[input + 2] + 128) >> 8);
            }
            return result;
        }

        private static void Smooth(byte[] color, int width, int height, int passes, CancellationToken token)
        {
            // A separable 1-2-1 filter attenuates texture and JPEG noise before edge detection.
            var scratch = new byte[color.Length];
            int stride = width * 3;
            for (int pass = 0; pass < passes; pass++)
            {
                for (int y = 0; y < height; y++)
                {
                    token.ThrowIfCancellationRequested();
                    int start = y * stride;
                    for (int x = 0; x < stride; x++)
                    {
                        int left = x >= 3 ? x - 3 : x;
                        int right = x + 3 < stride ? x + 3 : x;
                        scratch[start + x] = (byte)((color[start + left] + 2 * color[start + x] +
                            color[start + right] + 2) / 4);
                    }
                }
                for (int y = 0; y < height; y++)
                {
                    token.ThrowIfCancellationRequested();
                    int above = Math.Max(y - 1, 0) * stride;
                    int center = y * stride;
                    int below = Math.Min(y + 1, height - 1) * stride;
                    for (int x = 0; x < stride; x++)
                        color[center + x] = (byte)((scratch[above + x] + 2 * scratch[center + x] +
                            scratch[below + x] + 2) / 4);
                }
            }
        }

        private static void FindSignals(byte[] color, byte[] originalLuma, byte[] luma, ushort[] edges,
            ushort[] ridges, int width, int height, int reach, CancellationToken token)
        {
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                int row = y * width;
                int above = Math.Max(y - 1, 0) * width;
                int below = Math.Min(y + 1, height - 1) * width;
                for (int x = 0; x < width; x++)
                {
                    int center = row + x;
                    int left = row + Math.Max(x - 1, 0);
                    int right = row + Math.Min(x + 1, width - 1);
                    int top = above + x;
                    int bottom = below + x;
                    int dx = luma[right] - luma[left];
                    int dy = luma[bottom] - luma[top];
                    int strength = Magnitude(dx, dy);
                    for (int channel = 0; channel < 3; channel++)
                    {
                        int colorX = color[right * 3 + channel] - color[left * 3 + channel];
                        int colorY = color[bottom * 3 + channel] - color[top * 3 + channel];
                        int colorStrength = Magnitude(colorX, colorY) * 3 / 5;
                        if (colorStrength > strength)
                        {
                            strength = colorStrength;
                            dx = colorX;
                            dy = colorY;
                        }
                    }
                    edges[center] = (ushort)((strength << 2) | GradientDirection(dx, dy));

                    int darkness = (originalLuma[center] + 3 * luma[center] + 2) / 4;
                    int bestRidge = 0;
                    for (int direction = 0; direction < NormalX.Length; direction++)
                    {
                        int first = Along(x, y, direction, -reach, width, height);
                        int second = Along(x, y, direction, reach, width, height);
                        int contrast = Math.Min(luma[first], luma[second]) - darkness;
                        int score = (contrast * 3 / 2 << 2) | direction;
                        if (contrast > 0 && score > bestRidge)
                            bestRidge = score;
                    }
                    ridges[center] = (ushort)bestRidge;
                }
            }
        }

        private static int Magnitude(int dx, int dy)
        {
            int x = Math.Abs(dx);
            int y = Math.Abs(dy);
            return Math.Max(x, y) + Math.Min(x, y) * 3 / 8;
        }

        private static int GradientDirection(int dx, int dy)
        {
            int x = Math.Abs(dx);
            int y = Math.Abs(dy);
            if (5 * y <= 2 * x)
                return 0;
            if (5 * x <= 2 * y)
                return 2;
            return (dx < 0) == (dy < 0) ? 1 : 3;
        }

        private static int Along(int x, int y, int direction, int step, int width, int height)
        {
            int nextX = Math.Max(0, Math.Min(width - 1, x + NormalX[direction] * step));
            int nextY = Math.Max(0, Math.Min(height - 1, y + NormalY[direction] * step));
            return nextY * width + nextX;
        }

        private static byte[] ThinSignals(ushort[] edges, ushort[] ridges, int width, int height,
            int reach, int strong, int weak, CancellationToken token)
        {
            var ridgePeaks = new byte[ridges.Length];
            var candidates = new byte[ridges.Length];
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < width; x++)
                {
                    int point = y * width + x;
                    ridgePeaks[point] = (byte)Math.Min(255, Peak(ridges, x, y, point, width, height, weak));
                }
            }
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < width; x++)
                {
                    int point = y * width + x;
                    int edge = Peak(edges, x, y, point, width, height, weak);
                    int ridge = ridgePeaks[point];

                    // A dark drawn stroke already gives a usable center line. Avoid
                    // tracing both of its sides as separate color boundaries.
                    if (edge > ridge)
                    {
                        int direction = edges[point] & 3;
                        int replacement = Math.Max(strong, edge / 3);
                        for (int offset = -reach; offset <= reach; offset++)
                        {
                            if (ridgePeaks[Along(x, y, direction, offset, width, height)] >= replacement)
                            {
                                edge = 0;
                                break;
                            }
                        }
                    }
                    candidates[point] = (byte)Math.Min(255, Math.Max(ridge, edge));
                }
            }
            return candidates;
        }

        private static int Peak(ushort[] signal, int x, int y, int point, int width, int height, int threshold)
        {
            int item = signal[point];
            int strength = item >> 2;
            if (strength < threshold)
                return 0;

            int direction = item & 3;
            int previous = Along(x, y, direction, -1, width, height);
            int next = Along(x, y, direction, 1, width, height);
            if (previous != point && strength <= (signal[previous] >> 2))
                return 0;
            if (next != point && strength < (signal[next] >> 2))
                return 0;
            return strength;
        }

        private static byte[] KeepLines(byte[] candidates, int width, int height, int strong, int weak,
            int minimumLength, CancellationToken token)
        {
            var ink = new byte[candidates.Length];
            var component = new int[candidates.Length];
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                int end = (y + 1) * width;
                for (int start = y * width; start < end; start++)
                {
                    if (candidates[start] == 0)
                        continue;

                    bool hasStrong = candidates[start] >= strong;
                    ink[start] = Coverage(candidates[start], strong, weak);
                    candidates[start] = 0;
                    component[0] = start;
                    int count = 1;
                    for (int head = 0; head < count; head++)
                    {
                        if ((head & 1023) == 0)
                            token.ThrowIfCancellationRequested();
                        int point = component[head];
                        int row = point / width;
                        int column = point - row * width;
                        for (int ny = Math.Max(row - 1, 0); ny <= Math.Min(row + 1, height - 1); ny++)
                        {
                            for (int nx = Math.Max(column - 1, 0); nx <= Math.Min(column + 1, width - 1); nx++)
                            {
                                int neighbor = ny * width + nx;
                                int value = candidates[neighbor];
                                if (value == 0)
                                    continue;
                                hasStrong |= value >= strong;
                                ink[neighbor] = Coverage(value, strong, weak);
                                candidates[neighbor] = 0;
                                component[count++] = neighbor;
                            }
                        }
                    }

                    if (!hasStrong || count < minimumLength)
                    {
                        for (int point = 0; point < count; point++)
                            ink[component[point]] = 0;
                    }
                }
            }
            return ink;
        }

        private static byte Coverage(int response, int strong, int weak)
        {
            if (response >= strong)
                return (byte)Math.Min(255, 215 + 3 * (response - strong));
            return (byte)(82 + (response - weak) * 133 / (strong - weak));
        }

        private static Bitmap WriteContours(byte[] ink, int width, int height, int softEdge, CancellationToken token)
        {
            var result = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            try
            {
                BitmapData data = result.LockBits(new Rectangle(0, 0, width, height),
                    ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    var row = new byte[width * 3];
                    for (int y = 0; y < height; y++)
                    {
                        token.ThrowIfCancellationRequested();
                        for (int x = 0; x < width; x++)
                        {
                            int opacity = ink[y * width + x];
                            if (opacity == 0)
                                opacity = NeighborCoverage(ink, x, y, width, height, softEdge);
                            byte paper = (byte)(255 - opacity);
                            int offset = x * 3;
                            row[offset] = row[offset + 1] = row[offset + 2] = paper;
                        }
                        Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, y * data.Stride), row.Length);
                    }
                }
                finally
                {
                    result.UnlockBits(data);
                }
                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        private static int NeighborCoverage(byte[] ink, int x, int y, int width, int height, int softEdge)
        {
            int row = y * width;
            int left = x > 0 ? ink[row + x - 1] : 0;
            int right = x + 1 < width ? ink[row + x + 1] : 0;
            int above = y > 0 ? ink[row - width + x] : 0;
            int below = y + 1 < height ? ink[row + width + x] : 0;
            int opposing = Math.Max(Math.Min(left, right), Math.Min(above, below));
            if (x > 0 && x + 1 < width && y > 0 && y + 1 < height)
            {
                int firstDiagonal = Math.Min(ink[row - width + x - 1], ink[row + width + x + 1]);
                int secondDiagonal = Math.Min(ink[row - width + x + 1], ink[row + width + x - 1]);
                opposing = Math.Max(opposing, Math.Max(firstDiagonal, secondDiagonal) * 3 / 4);
            }
            int neighbor = Math.Max(Math.Max(left, right), Math.Max(above, below));
            return opposing >= 150 ? opposing * 3 / 4 : neighbor * softEdge / 255;
        }
    }
}
