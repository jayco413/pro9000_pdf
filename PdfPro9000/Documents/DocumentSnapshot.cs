namespace PdfPro9000.Documents
{
    /// <summary>
    /// A saved copy of a document for undo and redo, with the password needed to open it again (protecting or
    /// unprotecting a document changes the password between snapshots).
    /// </summary>
    public sealed record DocumentSnapshot(byte[] Bytes, string? Password);
}
