namespace PdfPro9000.Services
{
    /// <summary>A PDF read from a file (or made from an image), with the password that opens it.</summary>
    public sealed record SourcePdf(byte[] Bytes, string? Password);
}
