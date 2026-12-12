namespace PdfPro9000.Dialogs
{
    /// <summary>
    /// The button the person chose in a <see cref="MessageDialog"/>. Closing the window counts as Cancel (or No when
    /// there is no Cancel button).
    /// </summary>
    public enum MessageResult
    {
        /// <summary>OK was chosen.</summary>
        Ok,
        /// <summary>Cancel was chosen, or the window was closed when it had a Cancel button.</summary>
        Cancel,
        /// <summary>Yes was chosen.</summary>
        Yes,
        /// <summary>No was chosen, or the window was closed when it had No but no Cancel button.</summary>
        No,
    }
}
