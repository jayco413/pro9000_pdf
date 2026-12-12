using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Builds the strokes for line and arrow annotations, which are saved as ink so every viewer draws them.
    /// </summary>
    public static class ArrowGeometry
    {
        /// <summary>
        /// The two short strokes that form an arrowhead at <paramref name="tip"/>, for a shaft from <paramref name="tail"/>.
        /// </summary>
        /// <param name="tail">Start of the arrow.</param>
        /// <param name="tip">Point of the arrow.</param>
        /// <param name="strokeWidth">Line width in points; the head grows with it.</param>
        public static IReadOnlyList<IReadOnlyList<PdfPoint>> Head(PdfPoint tail, PdfPoint tip, double strokeWidth)
        {
            var dx = tip.X - tail.X;
            var dy = tip.Y - tail.Y;
            var length = Math.Sqrt((dx * dx) + (dy * dy));
            if (length < 1e-6)
            {
                return Array.Empty<IReadOnlyList<PdfPoint>>();
            }

            var headLength = Math.Min(length * 0.4, Math.Max(8, strokeWidth * 5));
            var ux = dx / length;
            var uy = dy / length;
            // 30 degrees either side of the shaft.
            const double cos = 0.8660254037844387;
            const double sin = 0.5;
            var left = new PdfPoint(tip.X - (headLength * ((ux * cos) - (uy * sin))), tip.Y - (headLength * ((uy * cos) + (ux * sin))));
            var right = new PdfPoint(tip.X - (headLength * ((ux * cos) + (uy * sin))), tip.Y - (headLength * ((uy * cos) - (ux * sin))));
            return new IReadOnlyList<PdfPoint>[] { new[] { left, tip }, new[] { right, tip } };
        }

        /// <summary>
        /// The bounding rectangle of a set of strokes, grown by half the stroke width so wide lines are not clipped.
        /// </summary>
        public static PdfRect Bounds(IEnumerable<IReadOnlyList<PdfPoint>> strokes, double strokeWidth)
        {
            var points = strokes.SelectMany(s => s).ToList();
            if (points.Count == 0)
            {
                return default;
            }

            var rect = new PdfRect(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
            return rect.Inflate(Math.Max(1, strokeWidth));
        }
    }
}
