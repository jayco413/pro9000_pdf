namespace PdfPro9000.Domain.Models
{
    /// <summary>An area on one page, in page space.</summary>
    public readonly record struct PageArea(int PageIndex, PdfRect Rect);
}
