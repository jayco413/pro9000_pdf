using PdfPro9000.Platform.Pdfium;
using PdfSharp.Pdf.IO;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Opens and saves whole documents with PDFsharp, for the edits PDFium can't write (encryption, bookmarks, page
    /// labels).
    /// </summary>
    internal static class PdfSharpFiles
    {
        public static PdfSharp.Pdf.PdfDocument Open(byte[] bytes, string? password)
        {
            try
            {
                var stream = new MemoryStream(bytes, writable: false);
                return string.IsNullOrEmpty(password)
                    ? PdfReader.Open(stream, PdfDocumentOpenMode.Modify)
                    : PdfReader.Open(stream, password, PdfDocumentOpenMode.Modify);
            }
            catch (PdfReaderException ex)
            {
                throw new PdfOperationException($"The document couldn't be changed: {ex.Message}");
            }
            catch (InvalidOperationException ex)
            {
                // PDFsharp needs the permissions (owner) password to modify an encrypted file.
                throw new PdfOperationException($"The document couldn't be changed: {ex.Message}");
            }
        }

        public static byte[] Save(PdfSharp.Pdf.PdfDocument document)
        {
            using var output = new MemoryStream();
            document.Save(output, false);
            return output.ToArray();
        }
    }
}
