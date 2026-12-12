namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// One match of a text search, with the line rectangles to highlight.
    /// </summary>
    public sealed record SearchHit(TextRange Range, IReadOnlyList<PdfRect> Rects);
}
