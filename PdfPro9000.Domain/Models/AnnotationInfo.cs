namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A comment or markup on a page, as listed in the Comments pane.
    /// </summary>
    /// <param name="PageIndex">Zero-based page index.</param>
    /// <param name="AnnotationIndex">Index of the annotation on its page at the time it was read.</param>
    /// <param name="Subtype">PDF annotation subtype name, such as Highlight or Ink.</param>
    /// <param name="Contents">The comment text, if any.</param>
    /// <param name="Author">The author (/T), if any.</param>
    /// <param name="Rect">The annotation rectangle in page space.</param>
    public sealed record AnnotationInfo(int PageIndex, int AnnotationIndex, string Subtype, string Contents, string Author, PdfRect Rect);
}
