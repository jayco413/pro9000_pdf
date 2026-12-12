using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using PdfSharp.Pdf.Signatures;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Makes the detached CMS (PKCS #7) signature PDFsharp embeds: SHA-256, the signing time, and the signer's
    /// certificate chain so readers can follow it to an authority.
    /// </summary>
    internal sealed class CmsDigitalSigner : IDigitalSigner
    {
        /// <summary>Room left in the signature's reserved space beyond what a trial signature needs.</summary>
        private const int SizeMargin = 1024;

        private readonly X509Certificate2 _certificate;
        private readonly DateTime _signedAt;

        public CmsDigitalSigner(X509Certificate2 certificate, DateTimeOffset signedAt)
        {
            _certificate = certificate;
            _signedAt = signedAt.UtcDateTime;
        }

        public string CertificateName => _certificate.GetNameInfo(X509NameType.SimpleName, false);

        public DateTime? SignatureDate => _signedAt.ToLocalTime();

        public async Task<int> GetSignatureSizeAsync()
        {
            // The size doesn't depend on what is signed, only that something is (CMS refuses empty content).
            using var sample = new MemoryStream(new byte[] { 0 });
            return (await GetSignatureAsync(sample)).Length + SizeMargin;
        }

        public Task<byte[]> GetSignatureAsync(Stream stream)
        {
            // PDFsharp's ranged stream knows its length and can go back to its start, but not report where it is,
            // which CopyToAsync asks; read exactly its length from the start.
            var data = new byte[stream.Length];
            stream.Position = 0;
            var offset = 0;
            while (offset < data.Length)
            {
                var read = stream.Read(data, offset, data.Length - offset);
                if (read == 0)
                {
                    break;
                }

                offset += read;
            }

            var cms = new SignedCms(new ContentInfo(data), detached: true);
            var signer = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, _certificate)
            {
                DigestAlgorithm = new Oid("2.16.840.1.101.3.4.2.1"),
                IncludeOption = X509IncludeOption.WholeChain,
            };
            signer.SignedAttributes.Add(new Pkcs9SigningTime(_signedAt));

            // Not silent: a smart card or a protected key may need to ask for its PIN.
            cms.ComputeSignature(signer, silent: false);
            return Task.FromResult(cms.Encode());
        }
    }
}
