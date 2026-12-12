namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How to sign a document with a certificate.
    /// </summary>
    /// <param name="PageIndex">The page the visible signature goes on.</param>
    /// <param name="Box">Where it goes, in page space; null for a signature with nothing shown on the page.</param>
    /// <param name="Reason">Why the document is signed, if the signer says.</param>
    /// <param name="Location">Where it was signed, if the signer says.</param>
    public sealed record CertificateSignatureOptions(int PageIndex, PdfRect? Box, string Reason = "", string Location = "");
}
