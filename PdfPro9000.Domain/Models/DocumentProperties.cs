namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Information shown in the Document Properties window.
    /// </summary>
    public sealed record DocumentProperties
    {
        /// <summary>The document's title from its information dictionary.</summary>
        public string Title { get; init; } = string.Empty;

        /// <summary>Who wrote the document.</summary>
        public string Author { get; init; } = string.Empty;

        /// <summary>What the document is about.</summary>
        public string Subject { get; init; } = string.Empty;

        /// <summary>Keywords, as one string.</summary>
        public string Keywords { get; init; } = string.Empty;

        /// <summary>The program that made the original document the PDF was converted from.</summary>
        public string Creator { get; init; } = string.Empty;

        /// <summary>The program that wrote the PDF.</summary>
        public string Producer { get; init; } = string.Empty;

        /// <summary>When the document was created; null when the file doesn't say.</summary>
        public DateTimeOffset? Created { get; init; }

        /// <summary>When the document was last changed; null when the file doesn't say.</summary>
        public DateTimeOffset? Modified { get; init; }

        /// <summary>PDF version, such as "1.7".</summary>
        public string Version { get; init; } = string.Empty;

        /// <summary>Number of pages.</summary>
        public int PageCount { get; init; }

        /// <summary>True when the file is password-protected or encrypted.</summary>
        public bool IsEncrypted { get; init; }

        /// <summary>True when the document has fillable form fields.</summary>
        public bool HasForm { get; init; }
    }
}
