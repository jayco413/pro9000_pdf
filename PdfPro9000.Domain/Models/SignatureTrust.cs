namespace PdfPro9000.Domain.Models
{
    /// <summary>Whether a signer's certificate is trusted on this computer.</summary>
    public enum SignatureTrust
    {
        /// <summary>The signer's certificate leads to a certificate authority this computer trusts.</summary>
        Trusted,

        /// <summary>The certificate doesn't lead to a trusted authority (self-made, expired, or an unknown issuer).</summary>
        Unknown,
    }
}
