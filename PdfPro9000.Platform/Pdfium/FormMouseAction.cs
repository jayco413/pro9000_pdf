namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Mouse events forwarded to interactive form fields.
    /// </summary>
    public enum FormMouseAction
    {
        /// <summary>The pointer moved over the page.</summary>
        Move,
        /// <summary>The left button was pressed.</summary>
        Down,
        /// <summary>The left button was released.</summary>
        Up,
        /// <summary>The left button was double-clicked.</summary>
        DoubleClick,
    }
}
