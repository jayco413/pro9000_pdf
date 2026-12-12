using Avalonia.Platform.Storage;

namespace PdfPro9000.Services
{
    /// <summary>
    /// File type filters for the open and save pickers.
    /// </summary>
    public static class FileTypes
    {
        private static readonly string[] ImagePatterns = { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.tif", "*.tiff" };

        /// <summary>PDF files.</summary>
        public static FilePickerFileType Pdf { get; } = new("PDF files") { Patterns = new[] { "*.pdf" }, MimeTypes = new[] { "application/pdf" } };

        /// <summary>The image formats that can become PDF pages: PNG, JPEG, BMP, GIF and TIFF.</summary>
        public static FilePickerFileType Images { get; } = new("Images") { Patterns = ImagePatterns };

        /// <summary>PDF files and those images together, for combining and inserting.</summary>
        public static FilePickerFileType PdfAndImages { get; } = new("PDF and images") { Patterns = ImagePatterns.Prepend("*.pdf").ToArray() };

        /// <summary>Plain text files, such as exported document text.</summary>
        public static FilePickerFileType Text { get; } = new("Text files") { Patterns = new[] { "*.txt" }, MimeTypes = new[] { "text/plain" } };

        /// <summary>Digital ID files (PFX or P12) holding a certificate and private key for signing.</summary>
        public static FilePickerFileType DigitalId { get; } = new("Digital IDs") { Patterns = new[] { "*.pfx", "*.p12" } };

        /// <summary>Every file.</summary>
        public static FilePickerFileType All { get; } = new("All files") { Patterns = new[] { "*" } };
    }
}
