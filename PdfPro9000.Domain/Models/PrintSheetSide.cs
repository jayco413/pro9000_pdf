namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// One printed side of a sheet: its size in points as oriented, and the pages on it. A side with no
    /// placements prints blank (a booklet's padding).
    /// </summary>
    public sealed record PrintSheetSide(double Width, double Height, IReadOnlyList<PrintPlacement> Placements);
}
