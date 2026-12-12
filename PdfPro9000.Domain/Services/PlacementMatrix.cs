using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Works out the matrix that draws a page, in its own page space, at its placement on a printed sheet.
    /// </summary>
    public static class PlacementMatrix
    {
        /// <summary>
        /// The matrix from <paramref name="page"/>'s space (points, y up, before its /Rotate) to the sheet's PDF
        /// space (points from the sheet's bottom-left, y up), honoring the page's rotation and the placement's turn.
        /// </summary>
        public static AffineMatrix Compute(PageInfo page, PrintPlacement placement, double sheetHeight)
        {
            ArgumentNullException.ThrowIfNull(page);
            ArgumentNullException.ThrowIfNull(placement);

            // Every step is affine, so mapping three corners of the page is enough to recover the whole matrix.
            var width = Math.Max(1e-6, page.Width);
            var height = Math.Max(1e-6, page.Height);
            var origin = ToSheet(page, placement, sheetHeight, new PdfPoint(page.Left, page.Bottom));
            var alongX = ToSheet(page, placement, sheetHeight, new PdfPoint(page.Left + width, page.Bottom));
            var alongY = ToSheet(page, placement, sheetHeight, new PdfPoint(page.Left, page.Bottom + height));
            var a = (alongX.X - origin.X) / width;
            var b = (alongX.Y - origin.Y) / width;
            var c = (alongY.X - origin.X) / height;
            var d = (alongY.Y - origin.Y) / height;
            var e = origin.X - (a * page.Left) - (c * page.Bottom);
            var f = origin.Y - (b * page.Left) - (d * page.Bottom);
            return new AffineMatrix(a, b, c, d, e, f);
        }

        /// <summary>Maps one page-space point to sheet PDF space.</summary>
        public static PdfPoint ToSheet(PageInfo page, PrintPlacement placement, double sheetHeight, PdfPoint point)
        {
            // Displayed page, in points from its top-left, y down.
            var shown = PageTransform.ToView(page, point, 1.0);
            var displayWidth = page.DisplayWidth;
            var displayHeight = page.DisplayHeight;

            // The placement's clockwise turn, still y down.
            var (x, y, turnedWidth) = (((placement.QuarterTurns % 4) + 4) % 4) switch
            {
                1 => (displayHeight - shown.Y, shown.X, displayHeight),
                2 => (displayWidth - shown.X, displayHeight - shown.Y, displayWidth),
                3 => (shown.Y, displayWidth - shown.X, displayHeight),
                _ => (shown.X, shown.Y, displayWidth),
            };

            var scale = turnedWidth > 0 ? placement.Bounds.Width / turnedWidth : 0;
            var sheetX = placement.Bounds.X + (x * scale);
            var sheetY = placement.Bounds.Y + (y * scale);
            return new PdfPoint(sheetX, sheetHeight - sheetY);
        }
    }
}
