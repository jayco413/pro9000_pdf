using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Works out where to draw header, footer and watermark text so it reads upright on the displayed page,
    /// whatever the page's /Rotate value.
    /// </summary>
    public static class TextPlacementCalculator
    {
        /// <summary>
        /// Places one line of header or footer text.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="position">Corner or edge on the displayed page.</param>
        /// <param name="textWidth">Width of the text in points at the chosen size.</param>
        /// <param name="fontSize">Font size in points.</param>
        /// <param name="margin">Distance from the displayed page edges in points.</param>
        public static TextPlacement HeaderFooter(PageInfo page, PagePosition position, double textWidth, double fontSize, double margin)
        {
            var x = position switch
            {
                PagePosition.TopLeft or PagePosition.BottomLeft => margin,
                PagePosition.TopRight or PagePosition.BottomRight => page.DisplayWidth - margin - textWidth,
                _ => (page.DisplayWidth - textWidth) / 2,
            };
            // Display y grows downwards; the baseline sits a font size below the top margin, or on the bottom margin.
            var y = position is PagePosition.TopLeft or PagePosition.TopCenter or PagePosition.TopRight
                ? margin + fontSize
                : page.DisplayHeight - margin;
            return new TextPlacement(PageTransform.DisplayToPdf(page, x, y), UprightAngle(page));
        }

        /// <summary>
        /// Places a watermark centered on the displayed page at <paramref name="displayAngle"/> degrees
        /// (counter-clockwise as seen on screen).
        /// </summary>
        public static TextPlacement Watermark(PageInfo page, double textWidth, double fontSize, double displayAngle)
        {
            var radians = displayAngle * Math.PI / 180;
            // Start the baseline half the text width back along the text direction, and drop it by a third of the
            // font size so the visual middle of the letters lands on the page center. Display y grows downwards.
            var halfWidth = textWidth / 2;
            var drop = fontSize / 3;
            var cx = page.DisplayWidth / 2;
            var cy = page.DisplayHeight / 2;
            var x = cx - (halfWidth * Math.Cos(radians)) + (drop * Math.Sin(radians));
            var y = cy + (halfWidth * Math.Sin(radians)) + (drop * Math.Cos(radians));
            return new TextPlacement(PageTransform.DisplayToPdf(page, x, y), UprightAngle(page) + displayAngle);
        }

        /// <summary>
        /// The page-space angle at which text appears horizontal on the displayed page. A page shown rotated
        /// clockwise needs its text turned counter-clockwise by the same amount.
        /// </summary>
        public static double UprightAngle(PageInfo page) => (((page.Rotation % 4) + 4) % 4) * 90.0;
    }
}
