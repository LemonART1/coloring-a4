using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace ColoringA4
{
    internal static class A4Pdf
    {
        private const float PointsPerMillimetre = 72f / 25.4f;

        internal static void Save(Bitmap artwork, string path, bool landscape)
        {
            string destination = Path.GetFullPath(path);
            string temporary = Path.Combine(Path.GetDirectoryName(destination),
                ".coloring-" + Guid.NewGuid().ToString("N") + ".tmp");

            try
            {
                using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    WriteDocument(file, artwork, landscape);
                    file.Flush(true);
                }

                if (File.Exists(destination))
                    File.Replace(temporary, destination, null);
                else
                    File.Move(temporary, destination);
            }
            catch
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                throw;
            }
        }

        private static void WriteDocument(Stream file, Bitmap artwork, bool landscape)
        {
            float shortSide = ArtworkLayout.ShortSideMillimeters * PointsPerMillimetre;
            float longSide = ArtworkLayout.LongSideMillimeters * PointsPerMillimetre;
            float pageWidth = landscape ? longSide : shortSide;
            float pageHeight = landscape ? shortSide : longSide;
            var page = new RectangleF(0, 0, pageWidth, pageHeight);
            RectangleF image = ArtworkLayout.Fit(artwork.Size, ArtworkLayout.PaperArea(page, landscape));

            var offsets = new long[6];
            WriteAscii(file, "%PDF-1.4\n%");
            byte[] marker = { 0xE2, 0xE3, 0xCF, 0xD3, 0x0A };
            file.Write(marker, 0, marker.Length);

            StartObject(file, offsets, 1);
            WriteAscii(file, "<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

            StartObject(file, offsets, 2);
            WriteAscii(file, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");

            StartObject(file, offsets, 3);
            WriteAscii(file, Format("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {0:0.######} {1:0.######}] " +
                "/Resources << /XObject << /Artwork 5 0 R >> >> /Contents 4 0 R >>\nendobj\n", pageWidth, pageHeight));

            StartObject(file, offsets, 4);
            byte[] pageContents = Encoding.ASCII.GetBytes(Format("q\n{0:0.######} 0 0 {1:0.######} {2:0.######} {3:0.######} cm\n/Artwork Do\nQ\n",
                image.Width, image.Height, image.X, pageHeight - image.Bottom));
            WriteAscii(file, Format("<< /Length {0} >>\nstream\n", pageContents.Length));
            file.Write(pageContents, 0, pageContents.Length);
            WriteAscii(file, "\nendstream\nendobj\n");

            StartObject(file, offsets, 5);
            byte[] pixels = CompressImage(GetGrayscalePixels(artwork));
            WriteAscii(file, Format("<< /Type /XObject /Subtype /Image /Width {0} /Height {1} " +
                "/ColorSpace /DeviceGray /BitsPerComponent 8 /Interpolate true /Filter /FlateDecode /Length {2} >>\nstream\n",
                artwork.Width, artwork.Height, pixels.Length));
            file.Write(pixels, 0, pixels.Length);
            WriteAscii(file, "\nendstream\nendobj\n");

            long crossReference = file.Position;
            WriteAscii(file, Format("xref\n0 {0}\n0000000000 65535 f \n", offsets.Length));
            for (int index = 1; index < offsets.Length; index++)
                WriteAscii(file, Format("{0:0000000000} 00000 n \n", offsets[index]));
            WriteAscii(file, Format("trailer\n<< /Size {0} /Root 1 0 R >>\nstartxref\n{1}\n%%EOF\n",
                offsets.Length, crossReference));
        }

        private static byte[] GetGrayscalePixels(Bitmap image)
        {
            if (image.PixelFormat == PixelFormat.Format32bppArgb)
                return ReadGrayscalePixels(image);

            using (var converted = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics graphics = Graphics.FromImage(converted))
                {
                    graphics.Clear(Color.White);
                    graphics.DrawImage(image, new Rectangle(Point.Empty, image.Size),
                        0, 0, image.Width, image.Height, GraphicsUnit.Pixel);
                }
                return ReadGrayscalePixels(converted);
            }
        }

        private static byte[] ReadGrayscalePixels(Bitmap image)
        {
            byte[] grayscale = new byte[image.Width * image.Height];
            byte[] scan = new byte[image.Width * 4];
            var bounds = new Rectangle(Point.Empty, image.Size);
            BitmapData data = image.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < image.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), scan, 0, scan.Length);
                    int row = y * image.Width;
                    for (int x = 0; x < image.Width; x++)
                    {
                        int pixel = x * 4;
                        int luminance = scan[pixel] * 29 + scan[pixel + 1] * 150 + scan[pixel + 2] * 77;
                        int alpha = scan[pixel + 3];
                        int onWhite = luminance * alpha + 255 * 256 * (255 - alpha);
                        grayscale[row + x] = (byte)((onWhite + 128 * 255) / (256 * 255));
                    }
                }
            }
            finally
            {
                image.UnlockBits(data);
            }
            return grayscale;
        }

        private static byte[] CompressImage(byte[] grayscale)
        {
            using (var compressed = new MemoryStream())
            {
                // PDF FlateDecode expects zlib framing around the raw DEFLATE stream.
                compressed.WriteByte(0x78);
                compressed.WriteByte(0x9C);
                using (var deflate = new DeflateStream(compressed, CompressionMode.Compress, true))
                    deflate.Write(grayscale, 0, grayscale.Length);

                const uint AdlerModulus = 65521;
                uint low = 1;
                uint high = 0;
                foreach (byte sample in grayscale)
                {
                    low = (low + sample) % AdlerModulus;
                    high = (high + low) % AdlerModulus;
                }
                compressed.WriteByte((byte)(high >> 8));
                compressed.WriteByte((byte)high);
                compressed.WriteByte((byte)(low >> 8));
                compressed.WriteByte((byte)low);
                return compressed.ToArray();
            }
        }

        private static void StartObject(Stream file, long[] offsets, int index)
        {
            offsets[index] = file.Position;
            WriteAscii(file, Format("{0} 0 obj\n", index));
        }

        private static string Format(string format, params object[] values)
        {
            return string.Format(CultureInfo.InvariantCulture, format, values);
        }

        private static void WriteAscii(Stream file, string value)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(value);
            file.Write(bytes, 0, bytes.Length);
        }
    }
}
