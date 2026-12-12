namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Deployment configuration read from appsettings.json and its environment override.
    /// </summary>
    public sealed class AppConfiguration
    {
        /// <summary>Web address the Send feedback menu command opens. Only https addresses are opened.</summary>
        public string FeedbackUrl { get; set; } = string.Empty;

        /// <summary>How many files the File &gt; Open Recent list keeps.</summary>
        public int MaxRecentFiles { get; set; } = 10;

        /// <summary>Largest side of a page bitmap, in pixels. Larger zooms render only the visible part of a page.</summary>
        public int MaxRenderPixels { get; set; } = 4096;

        /// <summary>Resolution used when redaction rebuilds a page as an image.</summary>
        public int RedactionDpi { get; set; } = 200;

        /// <summary>
        /// Most memory, in megabytes, that undo history may use per document. Each step holds a copy of the whole
        /// document, so very large files keep fewer steps; the latest step is always kept.
        /// </summary>
        public int UndoMemoryMegabytes { get; set; } = 1024;
    }
}
