namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A sheet of paper in portrait orientation, in points, and the part of it the printer can print on.
    /// </summary>
    /// <param name="Width">Paper width in points (the shorter side).</param>
    /// <param name="Height">Paper height in points (the longer side).</param>
    /// <param name="Printable">The printable area in points from the paper's top-left corner, y down.</param>
    public sealed record PrintPaper(double Width, double Height, ViewRect Printable)
    {
        /// <summary>A sheet with the same margin on every side.</summary>
        public static PrintPaper WithMargin(double width, double height, double margin) =>
            new(width, height, new ViewRect(margin, margin, Math.Max(0, width - (2 * margin)), Math.Max(0, height - (2 * margin))));

        /// <summary>US Letter, 8.5 by 11 inches, with a quarter-inch margin.</summary>
        public static PrintPaper Letter { get; } = WithMargin(612, 792, 18);

        /// <summary>The largest of the four margins, in points.</summary>
        public double LargestMargin => Math.Max(
            Math.Max(Printable.X, Printable.Y),
            Math.Max(Width - Printable.Right, Height - Printable.Bottom));
    }
}
