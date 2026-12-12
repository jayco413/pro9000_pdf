using PdfPro9000.Domain.Models;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>One character of a text object being redacted: its text, where it starts, and whether it goes.</summary>
    internal readonly record struct RedactedChar(char Value, PdfPoint Origin, bool Removed);
}
