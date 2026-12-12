namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// A PDF could not be opened, read or changed. The message is written for the user.
    /// </summary>
    public class PdfOperationException : Exception
    {
        /// <param name="message">What went wrong, worded to be shown to the user.</param>
        public PdfOperationException(string message)
            : base(message)
        {
        }
    }
}
