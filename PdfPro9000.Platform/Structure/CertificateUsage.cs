using System.Security.Cryptography.X509Certificates;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Whether a certificate is meant for signing documents, used both when choosing a digital ID and when checking a
    /// signature: a certificate for something else (a web server's, say) proves nothing about who signed.
    /// </summary>
    internal static class CertificateUsage
    {
        /// <summary>Usages that mean "signs documents or messages for a person": document signing (RFC 9336 and
        /// Microsoft's), Adobe's Authentic Documents, email protection, client authentication (personal and smart-card
        /// certificates), and "any usage".</summary>
        private static readonly HashSet<string> SigningUsages =
        [
            "1.3.6.1.5.5.7.3.36",
            "1.3.6.1.4.1.311.10.3.12",
            "1.2.840.113583.1.1.5",
            "1.3.6.1.5.5.7.3.4",
            "1.3.6.1.5.5.7.3.2",
            "2.5.29.37.0",
        ];

        /// <summary>Usages that say outright the certificate is for signing documents or email.</summary>
        private static readonly HashSet<string> ExplicitSigningUsages =
        [
            "1.3.6.1.5.5.7.3.36",
            "1.3.6.1.4.1.311.10.3.12",
            "1.2.840.113583.1.1.5",
            "1.3.6.1.5.5.7.3.4",
        ];

        /// <summary>TLS server authentication: a website's certificate.</summary>
        private const string ServerAuthentication = "1.3.6.1.5.5.7.3.1";

        /// <summary>
        /// True when the certificate's key usage allows signatures and its extended usages (when it lists any) include
        /// one for signing. A certificate that lists no usages may be used for anything. A website's certificate
        /// often lists client authentication too, so one with server authentication counts only when it also names
        /// document signing or email outright; otherwise anyone with a web certificate for a lookalike domain could
        /// sign as a trusted identity.
        /// </summary>
        public static bool IsMeantForSigning(X509Certificate2 certificate)
        {
            ArgumentNullException.ThrowIfNull(certificate);
            foreach (var extension in certificate.Extensions)
            {
                if (extension is X509KeyUsageExtension keyUsage
                    && (keyUsage.KeyUsages & (X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation)) == 0)
                {
                    return false;
                }

                if (extension is X509EnhancedKeyUsageExtension enhanced && enhanced.EnhancedKeyUsages.Count > 0)
                {
                    var usages = enhanced.EnhancedKeyUsages.Cast<System.Security.Cryptography.Oid>().Select(oid => oid.Value ?? string.Empty).ToList();
                    if (!usages.Any(SigningUsages.Contains)
                        || (usages.Contains(ServerAuthentication) && !usages.Any(ExplicitSigningUsages.Contains)))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
