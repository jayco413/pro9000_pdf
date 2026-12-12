namespace PdfPro9000.Documents
{
    /// <summary>
    /// What an edit changed, so views can decide how much to refresh.
    /// </summary>
    public enum DocumentChange
    {
        /// <summary>Page content or annotations changed; pages stayed in place.</summary>
        Content,

        /// <summary>Pages were added, removed, moved or rotated, or the whole document was replaced.</summary>
        Structure,
    }
}
