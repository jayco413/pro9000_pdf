using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Zoom levels for the zoom box, Ctrl+plus/minus and Ctrl+wheel, and the fit-width / fit-page zooms.
    /// </summary>
    public static class ZoomCalculator
    {
        /// <summary>The zoom levels zooming in and out steps through, as factors (1.0 is 100%).</summary>
        public static IReadOnlyList<double> Steps { get; } = new[] { 0.1, 0.25, 0.33, 0.5, 0.67, 0.75, 1.0, 1.25, 1.5, 2.0, 3.0, 4.0, 6.0, 8.0, 12.0, 16.0 };

        /// <summary>The smallest zoom allowed.</summary>
        public static double MinZoom => Steps[0];

        /// <summary>The largest zoom allowed.</summary>
        public static double MaxZoom => Steps[^1];

        /// <summary>The next step above <paramref name="current"/>, or the largest zoom.</summary>
        public static double ZoomIn(double current) => Steps.FirstOrDefault(s => s > current + 1e-6, MaxZoom);

        /// <summary>The next step below <paramref name="current"/>, or the smallest zoom.</summary>
        public static double ZoomOut(double current) => Steps.LastOrDefault(s => s < current - 1e-6, MinZoom);

        /// <summary><paramref name="zoom"/> kept within the smallest and largest zoom.</summary>
        public static double Clamp(double zoom) => Math.Clamp(zoom, MinZoom, MaxZoom);

        /// <summary>
        /// The zoom at which the widest page (or page pair) fills the viewport width.
        /// </summary>
        public static double FitWidth(IReadOnlyList<PageInfo> pages, PageViewMode mode, double viewportWidth, double gap = 12)
        {
            if (pages.Count == 0 || viewportWidth <= 0)
            {
                return 1.0;
            }

            var columns = mode == PageViewMode.TwoPageContinuous ? 2 : 1;
            var widest = Enumerable.Range(0, columns).Sum(c => pages.Where(p => p.Index % columns == c).Select(p => p.DisplayWidth).DefaultIfEmpty(0).Max());
            var available = viewportWidth - (gap * (columns + 1));
            return widest <= 0 ? 1.0 : Clamp(available / (widest * PageTransform.DipsPerPoint));
        }

        /// <summary>
        /// The zoom at which a whole page fits inside the viewport.
        /// </summary>
        public static double FitPage(PageInfo page, PageViewMode mode, double viewportWidth, double viewportHeight, double gap = 12)
        {
            if (viewportWidth <= 0 || viewportHeight <= 0)
            {
                return 1.0;
            }

            var columns = mode == PageViewMode.TwoPageContinuous ? 2 : 1;
            var byWidth = (viewportWidth - (gap * (columns + 1))) / (page.DisplayWidth * columns * PageTransform.DipsPerPoint);
            var byHeight = (viewportHeight - (gap * 2)) / (page.DisplayHeight * PageTransform.DipsPerPoint);
            return Clamp(Math.Min(byWidth, byHeight));
        }

        /// <summary>
        /// The scroll offset that keeps the content point under the pointer in place when the zoom changes.
        /// </summary>
        public static double AnchoredOffset(double offset, double pointer, double oldZoom, double newZoom)
        {
            if (oldZoom <= 0)
            {
                return offset;
            }

            return Math.Max(0, ((offset + pointer) * (newZoom / oldZoom)) - pointer);
        }

        /// <summary>
        /// Parses what the user typed in the zoom box ("150", "150%", "1.5x").
        /// </summary>
        public static bool TryParsePercent(string? text, out double zoom)
        {
            zoom = 0;
            var trimmed = text?.Trim().TrimEnd('%').Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return false;
            }

            if (trimmed.EndsWith('x') && double.TryParse(trimmed[..^1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var factor))
            {
                zoom = Clamp(factor);
                return factor > 0;
            }

            if (double.TryParse(trimmed, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var percent) && percent > 0)
            {
                zoom = Clamp(percent / 100.0);
                return true;
            }

            return false;
        }
    }
}
