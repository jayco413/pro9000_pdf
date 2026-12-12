namespace PdfPro9000.Domain.Models
{
    /// <summary>A word of page text with the box around it.</summary>
    public readonly record struct PlacedWord(string Text, PdfRect Box);
}
