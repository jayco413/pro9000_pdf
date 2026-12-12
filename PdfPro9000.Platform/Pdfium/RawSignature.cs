namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>A signature as PDFium reads it from the file, before it is checked.</summary>
    internal sealed record RawSignature(byte[] Contents, int[] ByteRange, string SubFilter, string Reason, DateTimeOffset? Time);
}
