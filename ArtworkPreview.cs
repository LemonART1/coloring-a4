using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ColoringA4
{
    internal sealed class ArtworkPreview : Control
    {
        private static readonly Color Stage = Color.FromArgb(18, 20, 26);
        private static readonly Color StageEdge = Color.FromArgb(45, 49, 60);
        private static readonly Color PaperBorder = Color.FromArgb(202, 205, 212);
        private static readonly Color BlankPaper = Color.FromArgb(32, 35, 43);
        private static readonly Color BlankBorder = Color.FromArgb(70, 76, 94);
        private static readonly Color PaperCaption = Color.FromArgb(150, 158, 175);
        private static readonly Color DropCaption = Color.FromArgb(185, 192, 206);
        private readonly bool showPaper;
        private Bitmap artwork;
        private bool landscape;

        internal ArtworkPreview(bool showPaper)
        {
            this.showPaper = showPaper;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(32, 35, 43);
            AccessibleName = Strings.Get(showPaper ? "preview_coloring_name" : "preview_original_name");
            AccessibleRole = AccessibleRole.Graphic;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
        }

        internal void Display(Bitmap image, bool useLandscape)
        {
            artwork = image;
            landscape = useLandscape;
            Invalidate();
        }

        internal void RefreshTexts()
        {
            AccessibleName = Strings.Get(showPaper ? "preview_coloring_name" : "preview_original_name");
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics graphics = e.Graphics;
            RectangleF stage = RectangleF.Inflate(ClientRectangle, -0.5f, -0.5f);
            float scale = graphics.DpiX / 96f;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            DrawStage(graphics, stage, scale);
            RectangleF area = RectangleF.Inflate(stage, -18 * scale, -18 * scale);
            if (area.Width <= 0 || area.Height <= 0)
                return;

            if (showPaper)
            {
                int shortEdge = (int)ArtworkLayout.ShortSideMillimeters;
                int longEdge = (int)ArtworkLayout.LongSideMillimeters;
                var paperSize = landscape ? new Size(longEdge, shortEdge) : new Size(shortEdge, longEdge);
                RectangleF paper = ArtworkLayout.Fit(paperSize, area);
                // A blank white sheet glares in the dark window, so it stays dim
                // until there is a picture on it.
                DrawSheet(graphics, paper, scale, artwork == null);
                area = ArtworkLayout.PaperArea(paper, landscape);
            }

            if (artwork == null)
            {
                DrawEmptyState(graphics, area, scale);
                return;
            }

            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            RectangleF picture = ArtworkLayout.Fit(artwork.Size, area);
            if (!showPaper)
                DrawSheet(graphics, picture, scale, false);
            graphics.DrawImage(artwork, picture);
        }

        private static void DrawStage(Graphics graphics, RectangleF stage, float scale)
        {
            if (stage.Width <= 0 || stage.Height <= 0)
                return;
            using (var shape = ViewShape.RoundedRectangle(stage, 4 * scale))
            using (var surface = new SolidBrush(Stage))
            using (var line = new Pen(StageEdge))
            {
                graphics.FillPath(surface, shape);
                graphics.DrawPath(line, shape);
            }
        }

        private static void DrawSheet(Graphics graphics, RectangleF sheet, float scale, bool blank)
        {
            RectangleF shadow = sheet;
            shadow.Inflate(scale, 0);
            shadow.Offset(1 * scale, 3 * scale);
            using (var softShadow = new SolidBrush(Color.FromArgb(55, Color.Black)))
            using (var innerShadow = new SolidBrush(Color.FromArgb(60, Color.Black)))
            using (var outline = new Pen(blank ? BlankBorder : PaperBorder))
            using (var paper = new SolidBrush(blank ? BlankPaper : Color.White))
            {
                graphics.FillRectangle(softShadow, shadow);
                shadow = sheet;
                shadow.Offset(scale, 2 * scale);
                graphics.FillRectangle(innerShadow, shadow);
                graphics.FillRectangle(paper, sheet);
                graphics.DrawRectangle(outline, sheet.X, sheet.Y, sheet.Width, sheet.Height);
            }
        }

        private void DrawEmptyState(Graphics graphics, RectangleF area, float scale)
        {
            if (area.Width < 100 * scale || area.Height < 75 * scale)
            {
                DrawCaption(graphics, area);
                return;
            }

            RectangleF center = ArtworkLayout.Fit(new Size(280, 114), area);
            center = RectangleF.Inflate(center, Math.Min(0, (280 * scale - center.Width) / 2),
                Math.Min(0, (114 * scale - center.Height) / 2));
            if (!showPaper)
            {
                using (var border = new Pen(Color.FromArgb(85, 93, 117), scale))
                using (var shape = ViewShape.RoundedRectangle(center, 12 * scale))
                {
                    border.DashStyle = DashStyle.Dash;
                    graphics.DrawPath(border, shape);
                }
            }

            float anchorX = center.X + center.Width / 2;
            float anchorY = center.Y + center.Height / 2 - 13 * scale;
            DrawPlaceholderIcon(graphics, anchorX, anchorY, scale);
            DrawCaption(graphics, new RectangleF(area.X, anchorY + 19 * scale, area.Width, 23 * scale));
        }

        private void DrawCaption(Graphics graphics, RectangleF area)
        {
            string message = Strings.Get(showPaper ? "caption_coloring" : "caption_original");
            TextRenderer.DrawText(graphics, message, Font, Rectangle.Round(area), showPaper ? PaperCaption : DropCaption,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void DrawPlaceholderIcon(Graphics graphics, float x, float y, float scale)
        {
            using (var ink = new Pen(showPaper ? PaperCaption : Color.FromArgb(157, 157, 220), 1.5f * scale))
            {
                if (showPaper)
                {
                    PointF[] outline =
                    {
                        new PointF(x - 10 * scale, y - 14 * scale),
                        new PointF(x + 3 * scale, y - 14 * scale),
                        new PointF(x + 11 * scale, y - 6 * scale),
                        new PointF(x + 11 * scale, y + 14 * scale),
                        new PointF(x - 10 * scale, y + 14 * scale)
                    };
                    graphics.DrawPolygon(ink, outline);
                    graphics.DrawLine(ink, outline[1], new PointF(outline[1].X, outline[2].Y));
                    graphics.DrawLine(ink, outline[1].X, outline[2].Y, outline[2].X, outline[2].Y);
                }
                else
                {
                    var frame = new RectangleF(x - 14 * scale, y - 11 * scale, 28 * scale, 22 * scale);
                    using (var path = ViewShape.RoundedRectangle(frame, 3 * scale))
                        graphics.DrawPath(ink, path);
                    graphics.DrawEllipse(ink, x + 3 * scale, y - 6 * scale, 4 * scale, 4 * scale);
                    graphics.DrawLines(ink, new[]
                    {
                        new PointF(x - 11 * scale, y + 7 * scale),
                        new PointF(x - 4 * scale, y),
                        new PointF(x + 1 * scale, y + 5 * scale),
                        new PointF(x + 5 * scale, y + 2 * scale),
                        new PointF(x + 11 * scale, y + 7 * scale)
                    });
                }
            }
        }
    }

    internal static class ViewShape
    {
        internal static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
        {
            float diameter = Math.Min(2 * radius, Math.Min(bounds.Width, bounds.Height));
            var shape = new GraphicsPath();
            if (diameter <= 0)
                return shape;
            shape.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            shape.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            shape.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            shape.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            shape.CloseFigure();
            return shape;
        }
    }
}
