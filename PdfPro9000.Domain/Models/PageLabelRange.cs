namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// One entry of a document's page labels: from <paramref name="StartPage"/> until the next range, pages are
    /// labeled <paramref name="Prefix"/> followed by a number counted from <paramref name="FirstNumber"/>.
    /// </summary>
    /// <param name="StartPage">Zero-based index of the first page in the range.</param>
    /// <param name="Style">How the number is written.</param>
    /// <param name="Prefix">Text before the number.</param>
    /// <param name="FirstNumber">The number of the range's first page (1 or more).</param>
    public sealed record PageLabelRange(int StartPage, PageLabelStyle Style, string Prefix = "", int FirstNumber = 1);
}
