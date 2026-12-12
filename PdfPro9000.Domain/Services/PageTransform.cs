using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Converts between PDF page space and view space for a displayed page, taking the page's /Rotate into account.
    /// Matches PDFium's display matrix, so rendered bitmaps and overlays line up.
    /// </summary>
    public static class PageTransform
    {
        /// <summary>View units per point at 100% zoom: 96 DIPs per inch over 72 points per inch.</summary>
        public const double DipsPerPoint = 96.0 / 72.0;

        /// <summary>
        /// Maps a page-space point to view space. <paramref name="scale"/> is view units per point.
        /// </summary>
        public static ViewPoint ToView(PageInfo page, PdfPoint point, double scale)
        {
            // u runs left to right and v bottom to top across the unrotated crop box, both 0..1.
            var u = page.Width > 0 ? (point.X - page.Left) / page.Width : 0;
            var v = page.Height > 0 ? (point.Y - page.Bottom) / page.Height : 0;
            var w = page.DisplayWidth * scale;
            var h = page.DisplayHeight * scale;
            return Normalize(page.Rotation) switch
            {
                1 => new ViewPoint(v * w, u * h),
                2 => new ViewPoint((1 - u) * w, v * h),
                3 => new ViewPoint((1 - v) * w, (1 - u) * h),
                _ => new ViewPoint(u * w, (1 - v) * h),
            };
        }

        /// <summary>
        /// Maps a view-space point back to page space. The inverse of <see cref="ToView(PageInfo, PdfPoint, double)"/>.
        /// </summary>
        public static PdfPoint ToPdf(PageInfo page, ViewPoint point, double scale)
        {
            var w = page.DisplayWidth * scale;
            var h = page.DisplayHeight * scale;
            var x = w > 0 ? point.X / w : 0;
            var y = h > 0 ? point.Y / h : 0;
            var (u, v) = Normalize(page.Rotation) switch
            {
                1 => (y, x),
                2 => (1 - x, y),
                3 => (1 - y, 1 - x),
                _ => (x, 1 - y),
            };
            return new PdfPoint(page.Left + (u * page.Width), page.Bottom + (v * page.Height));
        }

        /// <summary>Maps a page-space rectangle to view space, as the view rectangle holding its corners.</summary>
        public static ViewRect ToView(PageInfo page, PdfRect rect, double scale)
        {
            var a = ToView(page, new PdfPoint(rect.Left, rect.Bottom), scale);
            var b = ToView(page, new PdfPoint(rect.Right, rect.Top), scale);
            return ViewRect.FromPoints(a, b);
        }

        /// <summary>Maps a view-space rectangle back to page space. The inverse of <see cref="ToView(PageInfo, PdfRect, double)"/>.</summary>
        public static PdfRect ToPdf(PageInfo page, ViewRect rect, double scale)
        {
            var a = ToPdf(page, new ViewPoint(rect.X, rect.Y), scale);
            var b = ToPdf(page, new ViewPoint(rect.Right, rect.Bottom), scale);
            return PdfRect.FromPoints(a, b);
        }

        /// <summary>
        /// Converts a displayed-page point measured in points from the top-left (y down) to page space.
        /// </summary>
        public static PdfPoint DisplayToPdf(PageInfo page, double x, double y) => ToPdf(page, new ViewPoint(x, y), 1.0);

        private static int Normalize(int rotation) => ((rotation % 4) + 4) % 4;
    }
}
