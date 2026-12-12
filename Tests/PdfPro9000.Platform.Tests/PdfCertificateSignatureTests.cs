using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Structure;

namespace PdfPro9000.Platform.Tests
{
    public class PdfCertificateSignatureTests
    {
        private static readonly PdfCertificateSigner Signer = new(new FixedClock());

        [Fact]
        public async Task Unsigned_HasNoSignatures()
        {
            Assert.Empty(await PdfSignatureVerifier.VerifyAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null));
        }

        [Fact]
        public async Task Signed_IsIntactButTheSelfMadeIdentityIsUnknown()
        {
            using var certificate = SelfSigned("Test Signer");

            var signed = await Signer.SignAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, certificate, new CertificateSignatureOptions(0, null, "Approved"));

            var check = Assert.Single(await PdfSignatureVerifier.VerifyAsync(signed, null));
            Assert.Equal("Test Signer", check.Signer);
            Assert.Equal(SignatureIntegrity.Intact, check.Integrity);
            Assert.Equal(SignatureTrust.Unknown, check.Trust);
            Assert.Contains("authority", check.TrustProblem, StringComparison.Ordinal);
            Assert.Equal("Approved", check.Reason);
            Assert.False(check.ChangedAfter);
            Assert.NotNull(check.SignedAt);
        }

        [Fact]
        public async Task ACertificateForSomethingElse_IsNotTrustedForSigning()
        {
            using var certificate = SelfSigned("www.example.com", "1.3.6.1.5.5.7.3.1");
            var signed = await Signer.SignAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, certificate, new CertificateSignatureOptions(0, null));

            var check = Assert.Single(await PdfSignatureVerifier.VerifyAsync(signed, null));

            Assert.Equal(SignatureIntegrity.Intact, check.Integrity);
            Assert.Equal(SignatureTrust.Unknown, check.Trust);
            Assert.Contains("meant for signing", check.TrustProblem);
        }

        [Fact]
        public void SigningUsages_AreAccepted_OthersRefused()
        {
            using var documentSigning = SelfSigned("Signer", "1.3.6.1.5.5.7.3.36");
            using var email = SelfSigned("Signer", "1.3.6.1.5.5.7.3.4");
            using var none = SelfSigned("Signer");
            using var server = SelfSigned("Server", "1.3.6.1.5.5.7.3.1");
            using var serverAndClient = SelfSigned("Server", "1.3.6.1.5.5.7.3.1", "1.3.6.1.5.5.7.3.2");
            using var serverAndEmail = SelfSigned("Signer", "1.3.6.1.5.5.7.3.1", "1.3.6.1.5.5.7.3.4");
            using var client = SelfSigned("Smart card", "1.3.6.1.5.5.7.3.2");

            Assert.True(PdfPro9000.Platform.Structure.CertificateUsage.IsMeantForSigning(documentSigning));
            Assert.True(PdfPro9000.Platform.Structure.CertificateUsage.IsMeantForSigning(email));
            Assert.True(PdfPro9000.Platform.Structure.CertificateUsage.IsMeantForSigning(none));
            Assert.False(PdfPro9000.Platform.Structure.CertificateUsage.IsMeantForSigning(server));
            Assert.False(PdfPro9000.Platform.Structure.CertificateUsage.IsMeantForSigning(serverAndClient));
            Assert.True(PdfPro9000.Platform.Structure.CertificateUsage.IsMeantForSigning(serverAndEmail));
            Assert.True(PdfPro9000.Platform.Structure.CertificateUsage.IsMeantForSigning(client));
        }

        [Fact]
        public async Task ChangingASignedByte_IsCaught()
        {
            using var certificate = SelfSigned("Test Signer");
            var signed = await Signer.SignAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, certificate, new CertificateSignatureOptions(0, null));

            // The page's content says "0 g"; make it "1 g" without changing any length.
            var tampered = (byte[])signed.Clone();
            var at = IndexOf(tampered, "0 g "u8.ToArray());
            Assert.True(at > 0);
            tampered[at] = (byte)'1';

            Assert.Equal(SignatureIntegrity.Altered, Assert.Single(await PdfSignatureVerifier.VerifyAsync(tampered, null)).Integrity);
        }

        [Fact]
        public async Task AddingToTheEnd_IsReportedButKeepsTheSignatureIntact()
        {
            using var certificate = SelfSigned("Test Signer");
            var signed = await Signer.SignAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, certificate, new CertificateSignatureOptions(0, null));
            var appended = signed.Concat("\n% a later addition\n"u8.ToArray()).ToArray();

            var check = Assert.Single(await PdfSignatureVerifier.VerifyAsync(appended, null));

            Assert.Equal(SignatureIntegrity.Intact, check.Integrity);
            Assert.True(check.ChangedAfter);
        }

        [Fact]
        public async Task VisibleSignature_IsDrawnInItsBox()
        {
            using var certificate = SelfSigned("Test Signer");
            var box = new PdfRect(200, 50, 380, 110);

            var signed = await Signer.SignAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, certificate, new CertificateSignatureOptions(0, box, "Approved", "Office"));

            Assert.Equal(SignatureIntegrity.Intact, Assert.Single(await PdfSignatureVerifier.VerifyAsync(signed, null)).Integrity);
            await using var document = await PdfiumDocument.OpenAsync(signed);
            var page = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 400, 400), new RenderOptions());
            var inside = Dark(page, 205, 400 - 105, 370, 400 - 55);
            var outside = Dark(page, 205, 400 - 190, 370, 400 - 130);
            var (minX, minY, maxX, maxY) = (400, 400, 0, 0);
            for (var y = 0; y < 400; y++)
            {
                for (var x = 101; x < 400; x++)
                {
                    var at2 = (y * page.Stride) + (x * 4);
                    if (page.Pixels[at2] < 200)
                    {
                        (minX, minY, maxX, maxY) = (Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
                    }
                }
            }

            Assert.True(inside > 100, $"Expected the signature's text and frame inside its box, found {inside} dark pixels; ink at x {minX}-{maxX}, y {minY}-{maxY}.");
            Assert.Equal(0, outside);
        }

        [Fact]
        public async Task EditingASignedDocument_SavesWithoutBreakingTheSignature()
        {
            using var certificate = SelfSigned("Test Signer");
            var signed = await Signer.SignAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, certificate, new CertificateSignatureOptions(0, null));
            await using var document = await PdfiumDocument.OpenAsync(signed);
            Assert.True(document.IsSigned);

            var unchanged = await document.SaveAsync();
            await new PdfAnnotationEditor(document, new FixedClock()).AddShapeAsync(0, ShapeKind.Rectangle, new PdfRect(200, 50, 300, 150), MarkupColor.Red, 2, "Jay");
            var edited = await document.SaveAsync();

            Assert.Equal(SignatureIntegrity.Intact, Assert.Single(await PdfSignatureVerifier.VerifyAsync(unchanged, null)).Integrity);
            var check = Assert.Single(await PdfSignatureVerifier.VerifyAsync(edited, null));
            Assert.Equal(SignatureIntegrity.Intact, check.Integrity);
            Assert.True(check.ChangedAfter);
            Assert.True(edited.AsSpan(0, signed.Length).SequenceEqual(signed));
            await using var reopened = await PdfiumDocument.OpenAsync(edited);
            Assert.Single(await new PdfAnnotationEditor(reopened, new FixedClock()).GetAnnotationsAsync(), a => a.Subtype == "Rectangle");
        }

        [Fact]
        public async Task SigningASignedDocument_IsRefused()
        {
            using var certificate = SelfSigned("Test Signer");
            var signed = await Signer.SignAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, certificate, new CertificateSignatureOptions(0, null));

            await Assert.ThrowsAsync<PdfOperationException>(() => Signer.SignAsync(signed, null, certificate, new CertificateSignatureOptions(0, null)));
        }

        [Fact]
        public async Task CertificateWithoutItsKey_IsRefused()
        {
            using var certificate = SelfSigned("Test Signer");
            using var publicOnly = X509CertificateLoader.LoadCertificate(certificate.Export(X509ContentType.Cert));

            await Assert.ThrowsAsync<PdfOperationException>(() => Signer.SignAsync(TestDocuments.MarkedPage(0, 0, 400, 400), null, publicOnly, new CertificateSignatureOptions(0, null)));
        }

        internal static X509Certificate2 SelfSigned(string name, params string[] usages)
        {
            using var key = RSA.Create(2048);
            var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, true));
            if (usages.Length > 0)
            {
                var oids = new OidCollection();
                foreach (var usage in usages)
                {
                    oids.Add(new Oid(usage));
                }

                request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(oids, false));
            }

            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        }

        private static int IndexOf(byte[] haystack, byte[] needle)
        {
            for (var i = 0; i <= haystack.Length - needle.Length; i++)
            {
                if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle))
                {
                    return i;
                }
            }

            return -1;
        }

        private static int Dark(RenderedPage page, int left, int top, int right, int bottom)
        {
            var count = 0;
            for (var y = top; y < bottom; y++)
            {
                for (var x = left; x < right; x++)
                {
                    var at = (y * page.Stride) + (x * 4);
                    count += page.Pixels[at] < 120 && page.Pixels[at + 1] < 120 && page.Pixels[at + 2] < 120 ? 1 : 0;
                }
            }

            return count;
        }
    }
}
