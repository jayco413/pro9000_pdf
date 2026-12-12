namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// The PDF is encrypted and the password was missing or wrong.
    /// </summary>
    public sealed class PdfPasswordException : PdfOperationException
    {
        /// <param name="passwordWasGiven">True when a password was tried and was wrong; false when none was given.</param>
        public PdfPasswordException(bool passwordWasGiven)
            : base(passwordWasGiven ? "The password is incorrect." : "This document is protected by a password.")
        {
            PasswordWasGiven = passwordWasGiven;
        }

        /// <summary>True when a password was tried and was wrong; false when the document needs one and none was given.</summary>
        public bool PasswordWasGiven { get; }
    }
}
