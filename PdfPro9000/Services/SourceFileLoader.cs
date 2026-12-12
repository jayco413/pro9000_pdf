using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Services
{
    /// <summary>
    /// Reads files to combine or insert: PDFs (asking for a password when needed) and images (made into PDF pages).
    /// </summary>
    public static class SourceFileLoader
    {
        private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff",
        };

        /// <summary>True when the file's extension is one of the image formats that become PDF pages.</summary>
        public static bool IsImage(string path) => ImageExtensions.Contains(Path.GetExtension(path));

        /// <summary>True for a PDF or one of the supported images, judged by extension.</summary>
        public static bool IsSupported(string path) => IsImage(path) || Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

        /// <param name="askPassword">Called with whether a wrong password was given; returns null to skip the file.</param>
        /// <returns>The PDF, or null when the person canceled the password prompt.</returns>
        /// <param name="path">The PDF or image file.</param>
        public static async Task<SourcePdf?> LoadAsync(string path, Func<bool, Task<string?>> askPassword)
        {
            if (IsImage(path))
            {
                return new SourcePdf(await PdfDocumentBuilder.FromImagesAsync(BitmapConversion.LoadImageFile(path)), null);
            }

            var bytes = await File.ReadAllBytesAsync(path);
            string? password = null;
            while (true)
            {
                try
                {
                    await using var document = await PdfiumDocument.OpenAsync(bytes, password);
                    return new SourcePdf(bytes, password);
                }
                catch (PdfPasswordException ex)
                {
                    password = await askPassword(ex.PasswordWasGiven);
                    if (password is null)
                    {
                        return null;
                    }
                }
            }
        }
    }
}
