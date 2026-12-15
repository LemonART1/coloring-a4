using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace ColoringA4
{
    internal static class A4Png
    {
        private const float Dpi = 300;

        internal static void Save(Bitmap artwork, string path, bool landscape)
        {
            int shortEdge = Pixels(ArtworkLayout.ShortSideMillimeters);
            int longEdge = Pixels(ArtworkLayout.LongSideMillimeters);
            var page = new Size(landscape ? longEdge : shortEdge, landscape ? shortEdge : longEdge);
            using (var sheet = new Bitmap(page.Width, page.Height, PixelFormat.Format24bppRgb))
            {
                sheet.SetResolution(Dpi, Dpi);
                using (Graphics graphics = Graphics.FromImage(sheet))
                {
                    graphics.Clear(Color.White);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    RectangleF area = ArtworkLayout.PaperArea(new RectangleF(Point.Empty, page), landscape);
                    graphics.DrawImage(artwork, ArtworkLayout.Fit(artwork.Size, area));
                }
                sheet.Save(path, ImageFormat.Png);
            }
        }

        private static int Pixels(float millimeters)
        {
            return (int)System.Math.Round(millimeters / 25.4f * Dpi);
        }
    }
}
