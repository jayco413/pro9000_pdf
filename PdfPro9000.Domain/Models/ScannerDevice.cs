namespace PdfPro9000.Domain.Models
{
    /// <summary>A scanner: the identifier the system uses for it and a name for people.</summary>
    public sealed record ScannerDevice(string Id, string Name);
}
