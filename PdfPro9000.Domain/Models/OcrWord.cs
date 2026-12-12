namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A word found by text recognition, with its box on the displayed page in points (y down).
    /// </summary>
    public sealed record OcrWord(string Text, ViewRect Box);
}
