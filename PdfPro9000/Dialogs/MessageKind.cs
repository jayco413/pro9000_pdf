namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// What a <see cref="MessageDialog"/> is about, shown as its icon.
    /// </summary>
    public enum MessageKind
    {
        /// <summary>A plain notice.</summary>
        Information,
        /// <summary>A question the person answers with the buttons.</summary>
        Question,
        /// <summary>Something the person should check before going on.</summary>
        Warning,
        /// <summary>Something failed.</summary>
        Error,
    }
}
