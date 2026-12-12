namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Text markup annotations that are anchored to selected text.
    /// </summary>
    public enum MarkupKind
    {
        /// <summary>A colored band behind the text.</summary>
        Highlight,
        /// <summary>A line under the text.</summary>
        Underline,
        /// <summary>A line through the text.</summary>
        StrikeOut,
    }
}
