namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// The straight lines and rectangles drawn on a page, in page space: what form layouts are made of.
    /// </summary>
    /// <param name="HorizontalLines">Horizontal lines (and thin filled bars), as their bounds.</param>
    /// <param name="Boxes">Closed axis-aligned rectangles that are outlined or filled.</param>
    public sealed record PageGeometry(IReadOnlyList<PdfRect> HorizontalLines, IReadOnlyList<PdfRect> Boxes)
    {
        /// <summary>A page with no lines or boxes.</summary>
        public static PageGeometry Empty { get; } = new(Array.Empty<PdfRect>(), Array.Empty<PdfRect>());

        /// <summary>Vertical lines (and thin upright bars), as their bounds: with horizontal lines they make table grids.</summary>
        public IReadOnlyList<PdfRect> VerticalLines { get; init; } = Array.Empty<PdfRect>();
    }
}
