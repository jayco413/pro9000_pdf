namespace PdfPro9000.Domain.Models
{
    /// <summary>A text object on a page, as read for grouping into lines.</summary>
    /// <param name="Index">Its index in the page's content.</param>
    /// <param name="Bounds">Its box in page space.</param>
    /// <param name="Text">What it says.</param>
    /// <param name="FontSize">Its size on the page, in points.</param>
    /// <param name="Origin">Where its baseline starts.</param>
    /// <param name="Upright">False when it is rotated or skewed; such text is never joined with other objects.</param>
    public sealed record PageTextObject(int Index, PdfRect Bounds, string Text, double FontSize, PdfPoint Origin, bool Upright);
}
