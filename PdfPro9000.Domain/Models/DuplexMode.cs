namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Whether to print on one or both sides of the paper, and which edge the sheet turns on.
    /// </summary>
    public enum DuplexMode
    {
        /// <summary>Print on one side only.</summary>
        OneSided,

        /// <summary>Print on both sides, turning on the long edge (like a book in portrait).</summary>
        LongEdge,

        /// <summary>Print on both sides, turning on the short edge (like a notepad, and how booklets print).</summary>
        ShortEdge,
    }
}
