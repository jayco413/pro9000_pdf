using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;
using PdfSharp.Drawing;
using PdfSharp.Pdf.Signatures;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Signs a document with a certificate (a digital ID), visibly in a box on a page or with nothing shown. PDFsharp
    /// writes the whole file anew, which would break signatures already in it, so signed documents are refused.
    /// </summary>
    public sealed class PdfCertificateSigner
    {
        private readonly IClock _clock;

        /// <param name="clock">Supplies the signing time.</param>
        public PdfCertificateSigner(IClock clock)
        {
            _clock = clock;
        }

        /// <summary>
        /// Signs the document; with a box in the options, the signature is shown there with the signer, date, reason and
        /// location.
        /// </summary>
        /// <param name="bytes">The current document.</param>
        /// <param name="password">Its password, if it is encrypted.</param>
        /// <param name="certificate">The digital ID to sign with; it must have its private key.</param>
        /// <param name="options">Page, optional box, reason and location.</param>
        /// <returns>The signed file.</returns>
        /// <exception cref="PdfOperationException">The certificate has no private key, the document is already signed, or the page isn't in the document.</exception>
        public async Task<byte[]> SignAsync(byte[] bytes, string? password, X509Certificate2 certificate, CertificateSignatureOptions options)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            ArgumentNullException.ThrowIfNull(certificate);
            ArgumentNullException.ThrowIfNull(options);
            if (!certificate.HasPrivateKey)
            {
                throw new PdfOperationException("This certificate can't sign: its private key isn't available.");
            }

            if ((await PdfSignatureVerifier.VerifyAsync(bytes, password)).Count > 0)
            {
                throw new PdfOperationException("This document is already signed. Adding another signature here would break the existing one.");
            }

            var now = _clock.Now;
            return await Task.Run(() =>
            {
                using var document = PdfSharpFiles.Open(bytes, password);
                if (options.PageIndex < 0 || options.PageIndex >= document.PageCount)
                {
                    throw new PdfOperationException("That page isn't in the document.");
                }

                var signer = new CmsDigitalSigner(certificate, now);
                var lines = new List<string>
                {
                    $"Digitally signed by {signer.CertificateName}",
                    $"Date: {now.ToLocalTime().ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)}",
                };
                if (options.Reason.Length > 0)
                {
                    lines.Add($"Reason: {options.Reason}");
                }

                if (options.Location.Length > 0)
                {
                    lines.Add($"Location: {options.Location}");
                }

                var settings = options.Box is { } box
                    ? new DigitalSignatureOptions
                    {
                        PageIndex = options.PageIndex,
                        Reason = options.Reason,
                        Location = options.Location,
                        AppName = "PDF Pro 9000",
                        Rectangle = new XRect(box.Left, box.Bottom, box.Width, box.Height),
                        AppearanceHandler = new SignatureAppearance(lines),
                    }
                    : new DigitalSignatureOptions
                    {
                        PageIndex = options.PageIndex,
                        Reason = options.Reason,
                        Location = options.Location,
                        AppName = "PDF Pro 9000",
                    };

                DigitalSignatureHandler.ForDocument(document, signer, settings);
                return PdfSharpFiles.Save(document);
            });
        }
    }
}
