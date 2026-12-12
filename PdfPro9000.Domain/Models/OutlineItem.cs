namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A bookmark from the document outline.
    /// </summary>
    /// <param name="Title">Bookmark text.</param>
    /// <param name="PageIndex">Destination page, or null when the bookmark has no page destination.</param>
    /// <param name="Children">Nested bookmarks.</param>
    public sealed record OutlineItem(string Title, int? PageIndex, IReadOnlyList<OutlineItem> Children);
}
