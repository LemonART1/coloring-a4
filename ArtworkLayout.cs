using System;
using System.Drawing;

namespace ColoringA4
{
    internal static class ArtworkLayout
    {
        internal const float ShortSideMillimeters = 210;
        internal const float LongSideMillimeters = 297;
        internal const float MarginMillimeters = 10;

        internal static RectangleF Fit(Size artworkSize, RectangleF area)
        {
            float scale = Math.Min(area.Width / artworkSize.Width, area.Height / artworkSize.Height);
            float width = artworkSize.Width * scale;
            float height = artworkSize.Height * scale;
            return new RectangleF(
                area.X + (area.Width - width) / 2,
                area.Y + (area.Height - height) / 2,
                width,
                height);
        }

        internal static RectangleF PaperArea(RectangleF page, bool landscape)
        {
            float shortEdge = landscape ? page.Height : page.Width;
            float margin = shortEdge * MarginMillimeters / ShortSideMillimeters;
            return RectangleF.Inflate(page, -margin, -margin);
        }
    }
}
