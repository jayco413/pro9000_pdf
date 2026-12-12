namespace PdfPro9000.Domain.Models
{
    /// <summary>One word of a page's text: its characters <c>[Start, End)</c> on page <c>PageIndex</c>.</summary>
    public readonly record struct TextToken(int PageIndex, int Start, int End, string Text);
}
