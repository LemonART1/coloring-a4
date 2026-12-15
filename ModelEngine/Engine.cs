using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace ColoringA4
{
    internal static class Engine
    {
        private const int MaximumSide = 1024;
        private const int ModelAlignment = 64;
        private const int MinimumPadding = 8;

        private static int Main(string[] arguments)
        {
            if (arguments.Length != 3)
                return 2;

            string temporary = null;
            try
            {
                string destination = Path.GetFullPath(arguments[2]);
                temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
                using (Bitmap input = ImageInput.Open(arguments[1]))
                using (Bitmap prepared = Prepare(input))
                using (Bitmap lines = Trace(arguments[0], prepared))
                {
                    using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        lines.Save(file, ImageFormat.Png);
                    File.Move(temporary, destination);
                }
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error.Message);
                return 1;
            }
            finally
            {
                if (temporary != null && File.Exists(temporary))
                {
                    try { File.Delete(temporary); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private static Bitmap Prepare(Bitmap source)
        {
            double scale = Math.Min(1, (double)MaximumSide / Math.Max(source.Width, source.Height));
            int width = Math.Max(1, (int)Math.Round(source.Width * scale));
            int height = Math.Max(1, (int)Math.Round(source.Height * scale));
            if (width == source.Width && height == source.Height)
                return (Bitmap)source.Clone();

            var resized = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(resized))
                using (var attributes = new ImageAttributes())
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    attributes.SetWrapMode(WrapMode.TileFlipXY);
                    graphics.DrawImage(source, new Rectangle(0, 0, width, height),
                        0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
                }
                return resized;
            }
            catch
            {
                resized.Dispose();
                throw;
            }
        }

        private static Bitmap Trace(string model, Bitmap artwork)
        {
            int canvasWidth = Aligned(artwork.Width + 2 * MinimumPadding);
            int canvasHeight = Aligned(artwork.Height + 2 * MinimumPadding);
            int left = (canvasWidth - artwork.Width) / 2;
            int top = (canvasHeight - artwork.Height) / 2;
            float[] gray = ReadGray(artwork, canvasWidth, canvasHeight, left, top);
            var input = new DenseTensor<float>(gray, new[] { 1, 1, canvasHeight, canvasWidth });

            using (var options = new SessionOptions())
            {
                options.IntraOpNumThreads = Math.Min(4, Environment.ProcessorCount);
                options.InterOpNumThreads = 1;
                using (var session = new InferenceSession(model, options))
                {
                    using (var outputs = session.Run(new[] { NamedOnnxValue.CreateFromTensor("gray", input) }))
                    {
                        float[] lines = outputs.Single(value => value.Name == "line").AsTensor<float>().ToArray();
                        if (lines.Length != gray.Length)
                            throw new InvalidDataException("The outline model returned an unexpected image size.");
                        return WriteGray(lines, artwork.Size, canvasWidth, left, top);
                    }
                }
            }
        }

        private static int Aligned(int size)
        {
            return ((size + ModelAlignment - 1) / ModelAlignment) * ModelAlignment;
        }

        private static float[] ReadGray(Bitmap artwork, int width, int height, int left, int top)
        {
            var gray = new float[width * height];
            var bounds = new Rectangle(Point.Empty, artwork.Size);
            BitmapData input = artwork.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                var row = new byte[artwork.Width * 3];
                int loaded = -1;
                for (int y = 0; y < height; y++)
                {
                    // Repeat the edge pixels into the padding: a flat white frame would
                    // be traced as a line along the picture border.
                    int sourceY = Math.Max(0, Math.Min(artwork.Height - 1, y - top));
                    if (sourceY != loaded)
                    {
                        Marshal.Copy(IntPtr.Add(input.Scan0, sourceY * input.Stride), row, 0, row.Length);
                        loaded = sourceY;
                    }
                    for (int x = 0; x < width; x++)
                    {
                        int pixel = Math.Max(0, Math.Min(artwork.Width - 1, x - left)) * 3;
                        gray[y * width + x] =
                            (114 * row[pixel] + 587 * row[pixel + 1] + 299 * row[pixel + 2] + 500) / 1000;
                    }
                }
                return gray;
            }
            finally
            {
                artwork.UnlockBits(input);
            }
        }

        private static Bitmap WriteGray(float[] samples, Size size, int stride, int left, int top)
        {
            var bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb);
            try
            {
                var bounds = new Rectangle(Point.Empty, size);
                BitmapData data = bitmap.LockBits(bounds, ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    var row = new byte[size.Width * 3];
                    for (int y = 0; y < size.Height; y++)
                    {
                        int source = (y + top) * stride + left;
                        for (int x = 0; x < size.Width; x++)
                        {
                            float sample = samples[source + x];
                            byte value = float.IsNaN(sample) ? (byte)255 :
                                (byte)Math.Max(0, Math.Min(255, sample + 0.5f));
                            int target = x * 3;
                            row[target] = row[target + 1] = row[target + 2] = value;
                        }
                        Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, y * data.Stride), row.Length);
                    }
                }
                finally
                {
                    bitmap.UnlockBits(data);
                }
                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }
    }
}
