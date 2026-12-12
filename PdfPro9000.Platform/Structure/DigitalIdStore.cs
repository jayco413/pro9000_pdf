using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Finds digital IDs to sign with: certificates in the current user's personal store that have their private key
    /// and are valid now, or a .pfx/.p12 file.
    /// </summary>
    public static class DigitalIdStore
    {

        /// <summary>The usable signing certificates; the caller disposes them.</summary>
        public static IReadOnlyList<X509Certificate2> ListSigningCertificates()
        {
            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            try
            {
                store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
            }
            catch (CryptographicException)
            {
                return Array.Empty<X509Certificate2>();
            }

            var now = DateTime.Now;
            var result = new List<X509Certificate2>();
            foreach (var certificate in store.Certificates)
            {
                if (certificate.HasPrivateKey && certificate.NotBefore <= now && certificate.NotAfter >= now && CertificateUsage.IsMeantForSigning(certificate))
                {
                    result.Add(certificate);
                }
                else
                {
                    certificate.Dispose();
                }
            }

            return result;
        }

        /// <summary>Opens a digital ID file.</summary>
        /// <exception cref="PdfOperationException">The file can't be read or the password is wrong.</exception>
        public static X509Certificate2 LoadFile(string path, string password)
        {
            try
            {
                // On Windows the key stays in memory instead of being added to the user's key store.
                var flags = OperatingSystem.IsWindows() ? X509KeyStorageFlags.EphemeralKeySet : X509KeyStorageFlags.DefaultKeySet;
                var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password, flags);
                if (!certificate.HasPrivateKey)
                {
                    certificate.Dispose();
                    throw new PdfOperationException("That file has a certificate but not its private key, so it can't sign.");
                }

                return certificate;
            }
            catch (CryptographicException)
            {
                throw new PdfOperationException("The digital ID couldn't be opened. Check the password.");
            }
            catch (IOException ex)
            {
                throw new PdfOperationException($"The digital ID couldn't be read: {ex.Message}");
            }
        }

        /// <summary>A short label: the holder's name, who issued it and when it expires.</summary>
        public static string Describe(X509Certificate2 certificate)
        {
            ArgumentNullException.ThrowIfNull(certificate);
            var name = certificate.GetNameInfo(X509NameType.SimpleName, false);
            var issuer = certificate.GetNameInfo(X509NameType.SimpleName, true);
            var by = string.Equals(name, issuer, StringComparison.Ordinal) ? "self-made" : $"issued by {issuer}";
            return $"{name} ({by}, expires {certificate.NotAfter:d})";
        }
    }
}
