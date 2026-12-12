namespace PdfPro9000.Services.Printing
{
    /// <summary>
    /// The printers the system offers and which one is its default (null when there is none).
    /// </summary>
    public sealed record PrinterList(IReadOnlyList<string> Printers, string? Default);
}
