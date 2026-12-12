namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Where one page lands on a side of a sheet.
    /// </summary>
    /// <param name="PageIndex">Zero-based index of the page in the document.</param>
    /// <param name="Bounds">The page's area on the sheet in points from the sheet's top-left corner, y down, after turning.</param>
    /// <param name="QuarterTurns">Clockwise quarter turns applied to the page as displayed (0 or 1).</param>
    public sealed record PrintPlacement(int PageIndex, ViewRect Bounds, int QuarterTurns);
}
