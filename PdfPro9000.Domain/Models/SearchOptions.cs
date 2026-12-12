namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How a text search matches.
    /// </summary>
    public sealed record SearchOptions(bool MatchCase = false, bool WholeWords = false);
}
