namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A comment's drawing: PDF content stream operators, the box they draw in (/BBox) and the matrix that turns the
    /// box to match the page (/Matrix). Drawn text uses the font resource named /Helv (standard Helvetica).
    /// </summary>
    public sealed record AppearanceStream(string Content, PdfRect BoundingBox, AffineMatrix Matrix)
    {
        /// <summary>Whether the content uses the /Helv font resource.</summary>
        public bool UsesFont => Content.Contains("/Helv", StringComparison.Ordinal);
    }
}
