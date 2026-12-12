namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// One difference between an older and a newer document.
    /// </summary>
    /// <param name="Kind">What changed.</param>
    /// <param name="OldText">The older words (empty for added text).</param>
    /// <param name="NewText">The newer words (empty for deleted text).</param>
    /// <param name="NewAreas">Where the change is in the newer document; for deleted text, a small area where it was.</param>
    /// <param name="OldPageIndex">The page of the older document it comes from, or -1.</param>
    public sealed record ComparisonChange(ChangeKind Kind, string OldText, string NewText, IReadOnlyList<PageArea> NewAreas, int OldPageIndex);
}
