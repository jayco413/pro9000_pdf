namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// The printed sides in order, and whether the paper is used sideways (landscape) for all of them.
    /// </summary>
    public sealed record PrintPlan(bool Landscape, IReadOnlyList<PrintSheetSide> Sides);
}
