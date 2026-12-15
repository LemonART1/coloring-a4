using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ColoringA4
{
    internal sealed class NeuralContours
    {
        private static readonly string Package = Path.Combine(
            Path.GetDirectoryName(typeof(NeuralContours).Assembly.Location), "ModelEngine");
        private static readonly string EnginePath = Path.Combine(Package, "ColoringA4.Model.exe");
        private static readonly string ModelPath = Path.Combine(Package, "manga.onnx");
        private readonly object gate = new object();
        private int cachedRevision = -1;
        private Size size;
        private byte[] raw;

        internal static bool IsAvailable
        {
            get { return Environment.Is64BitOperatingSystem && File.Exists(EnginePath) && File.Exists(ModelPath); }
        }

        internal Bitmap Convert(Bitmap original, int revision, int detail, CancellationToken token)
        {
            lock (gate)
            {
                token.ThrowIfCancellationRequested();
                if (revision != cachedRevision || raw == null)
                {
                    using (Bitmap output = Infer(original, token))
                    {
                        raw = ImageInput.ReadBgr(output, output.Width, output.Height, token);
                        size = output.Size;
                        cachedRevision = revision;
                    }
                }
                return Render(detail, token);
            }
        }

        private static Bitmap Infer(Bitmap original, CancellationToken token)
        {
            string scratch = Path.Combine(Path.GetTempPath(), "ColoringA4-model-" + Guid.NewGuid().ToString("N"));
            string input = Path.Combine(scratch, "input.png");
            string output = Path.Combine(scratch, "output.png");
            Directory.CreateDirectory(scratch);
            try
            {
                original.Save(input, ImageFormat.Png);
                token.ThrowIfCancellationRequested();
                var start = new ProcessStartInfo
                {
                    FileName = EnginePath,
                    Arguments = Quote(ModelPath) + " " + Quote(input) + " " + Quote(output),
                    WorkingDirectory = Package,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (Process process = Process.Start(start))
                {
                    try
                    {
                        var elapsed = Stopwatch.StartNew();
                        while (!process.WaitForExit(100))
                        {
                            token.ThrowIfCancellationRequested();
                            if (elapsed.Elapsed.TotalSeconds >= 90)
                                throw new InvalidOperationException("Локальная модель заняла слишком много времени.");
                        }
                        token.ThrowIfCancellationRequested();
                        if (process.ExitCode != 0 || !File.Exists(output))
                            throw new InvalidOperationException(
                                "Локальная модель не обработала картинку. Можно выбрать другой режим.");
                        return ImageInput.Open(output);
                    }
                    finally
                    {
                        if (!process.HasExited)
                        {
                            try
                            {
                                process.Kill();
                                process.WaitForExit(3000);
                            }
                            catch (InvalidOperationException) { }
                        }
                    }
                }
            }
            finally
            {
                try
                {
                    foreach (string file in Directory.EnumerateFiles(scratch))
                        File.Delete(file);
                    Directory.Delete(scratch);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static string Quote(string path)
        {
            // Both model and scratch names are generated file paths without quotes.
            return "\"" + path + "\"";
        }

        private Bitmap Render(int detail, CancellationToken token)
        {
            int black = 68 - 31 * detail / 100;
            int white = 194 + 54 * detail / 100;
            var lookup = new byte[256];
            for (int level = 0; level < lookup.Length; level++)
                lookup[level] = (byte)Math.Max(0, Math.Min(255, (level - black) * 255 / (white - black)));

            var bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb);
            try
            {
                BitmapData data = bitmap.LockBits(new Rectangle(Point.Empty, size),
                    ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    var scan = new byte[size.Width * 3];
                    for (int y = 0; y < size.Height; y++)
                    {
                        token.ThrowIfCancellationRequested();
                        int start = y * scan.Length;
                        for (int x = 0; x < scan.Length; x += 3)
                            scan[x] = scan[x + 1] = scan[x + 2] = lookup[raw[start + x]];
                        Marshal.Copy(scan, 0, IntPtr.Add(data.Scan0, y * data.Stride), scan.Length);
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
