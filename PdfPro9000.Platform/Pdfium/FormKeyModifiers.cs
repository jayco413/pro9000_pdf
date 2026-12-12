namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Modifier keys passed to PDFium's form-fill events (FWL_EVENTFLAG values).
    /// </summary>
    [Flags]
    public enum FormKeyModifiers
    {
        /// <summary>No modifier key is held.</summary>
        None = 0,
        /// <summary>The Shift key is held.</summary>
        Shift = 1,
        /// <summary>The Ctrl key is held.</summary>
        Control = 2,
        /// <summary>The Alt key is held.</summary>
        Alt = 4,
    }
}
