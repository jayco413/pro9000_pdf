namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A clickable link on a page: either to another page or to a web address.
    /// </summary>
    public sealed record PageLink(PdfRect Rect, int? TargetPageIndex, string? Uri);
}
