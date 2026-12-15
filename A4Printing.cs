using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ColoringA4
{
    internal static class A4Printing
    {
        private const int PhysicalOffsetX = 112;
        private const int PhysicalOffsetY = 113;

        [DllImport("gdi32.dll")]
        private static extern int GetDeviceCaps(IntPtr device, int capability);

        internal static void ShowAndPrint(IWin32Window owner, Bitmap artwork, string filename, bool landscape)
        {
            using (var document = new PrintDocument())
            using (var dialog = new PrintDialog { Document = document, UseEXDialog = true })
            {
                document.DocumentName = filename + " - А4";
                document.DefaultPageSettings.Landscape = landscape;
                PaperSize initialPaper = FindA4(document.PrinterSettings);
                if (initialPaper != null)
                    document.DefaultPageSettings.PaperSize = initialPaper;
                if (dialog.ShowDialog(owner) != DialogResult.OK)
                    return;

                PaperSize paper = FindA4(document.PrinterSettings);
                if (paper == null)
                    throw new InvalidOperationException("У выбранного принтера нет формата бумаги А4.");
                document.DefaultPageSettings.PaperSize = paper;
                document.DefaultPageSettings.Landscape = landscape;
                document.PrintPage += delegate(object sender, PrintPageEventArgs args)
                {
                    DrawPage(args, artwork, landscape);
                };
                document.Print();
            }
        }

        private static PaperSize FindA4(PrinterSettings settings)
        {
            if (!settings.IsValid)
                return null;
            PaperSize sameSize = null;
            foreach (PaperSize paper in settings.PaperSizes)
            {
                if (paper.Kind == PaperKind.A4)
                    return paper;
                if (Math.Abs(paper.Width - 827) <= 2 && Math.Abs(paper.Height - 1169) <= 2)
                    sameSize = paper;
            }
            return sameSize;
        }

        private static void DrawPage(PrintPageEventArgs args, Bitmap artwork, bool landscape)
        {
            Graphics graphics = args.Graphics;
            RectangleF printable = graphics.VisibleClipBounds;
            PointF origin = GetPrinterOrigin(graphics);
            printable.Offset(origin);
            RectangleF available = RectangleF.Intersect(
                ArtworkLayout.PaperArea(args.PageBounds, landscape), printable);
            if (available.Width <= 0 || available.Height <= 0)
                throw new InvalidOperationException("Принтер вернул недопустимую область печати.");

            graphics.TranslateTransform(-origin.X, -origin.Y);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(artwork, ArtworkLayout.Fit(artwork.Size, available));
        }

        private static PointF GetPrinterOrigin(Graphics graphics)
        {
            float hundredthsPerPixelX = 100f / graphics.DpiX;
            float hundredthsPerPixelY = 100f / graphics.DpiY;
            // Some drivers report portrait dimensions in PageSettings for a landscape job.
            // The active printer context has the orientation used for this page.
            IntPtr device = graphics.GetHdc();
            try
            {
                return new PointF(GetDeviceCaps(device, PhysicalOffsetX) * hundredthsPerPixelX,
                    GetDeviceCaps(device, PhysicalOffsetY) * hundredthsPerPixelY);
            }
            finally
            {
                graphics.ReleaseHdc(device);
            }
        }
    }
}
