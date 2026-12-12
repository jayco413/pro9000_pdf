namespace PdfPro9000.Services
{
    /// <summary>A document to open in a new tab under a suggested file name.</summary>
    public sealed record NamedPdf(SourcePdf Pdf, string SuggestedName);
}
