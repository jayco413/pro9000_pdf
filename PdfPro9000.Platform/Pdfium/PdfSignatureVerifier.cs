using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Checks the digital signatures in a PDF: that the signed bytes are what was signed, and whether the signer's
    /// certificate leads to an authority this computer trusts and is meant for signing. Revocation isn't checked, because
    /// that would contact the certificate authority's servers every time a signed document opens. Certificates are checked
    /// at the current time: the signing time in a signature is the signer's own claim, not vouched for by anyone.
    /// </summary>
    public static class PdfSignatureVerifier
    {
        private static readonly Oid Sha1 = new("1.3.14.3.2.26");

        /// <summary>
        /// Checks every digital signature in a file.
        /// </summary>
        /// <param name="file">The complete file bytes, exactly as saved, since signatures cover byte ranges of the file.</param>
        /// <param name="password">The password it opens with, if it has one.</param>
        /// <returns>One result per signature, empty when the document isn't signed.</returns>
        public static async Task<IReadOnlyList<SignatureCheck>> VerifyAsync(byte[] file, string? password)
        {
            ArgumentNullException.ThrowIfNull(file);
            await using var document = await PdfiumDocument.OpenAsync(file, password);
            var raw = await document.Thread.InvokeAsync(() => ReadSignatures(document.Handle));
            return raw.Select(signature => Check(file, signature)).ToList();
        }

        /// <summary>Checks one signature's bytes against the file; the details come from PDFium.</summary>
        internal static SignatureCheck Check(byte[] file, RawSignature signature)
        {
            var range = signature.ByteRange.Select(n => (long)(uint)n).ToArray();
            var changedAfter = !SignatureByteRange.CoversWholeFile(range, file.LongLength);
            if (signature.Contents.Length == 0
                || !SignatureByteRange.IsSound(range, file.LongLength, signature.Contents.Length)
                || !SignatureByteRange.GapHoldsContents(file, range, signature.Contents))
            {
                // The file was rewritten after signing (or the signature is damaged): the signed bytes are gone.
                return new SignatureCheck("Unknown signer", signature.Time, signature.Reason, SignatureIntegrity.Altered, SignatureTrust.Unknown, "the signature doesn't cover the document properly.", false);
            }

            var signed = new byte[range[1] + range[3]];
            Array.Copy(file, range[0], signed, 0, range[1]);
            Array.Copy(file, range[2], signed, range[1], range[3]);
            SignedCms cms;
            try
            {
                var detached = signature.SubFilter is "adbe.pkcs7.detached" or "ETSI.CAdES.detached";
                if (!detached && signature.SubFilter != "adbe.pkcs7.sha1")
                {
                    return new SignatureCheck("Unknown signer", signature.Time, signature.Reason, SignatureIntegrity.Unknown, SignatureTrust.Unknown, $"its format ({signature.SubFilter}) isn't supported.", changedAfter);
                }

                cms = detached ? new SignedCms(new ContentInfo(signed), detached: true) : new SignedCms();
                cms.Decode(Trim(signature.Contents));
            }
            catch (CryptographicException)
            {
                return new SignatureCheck("Unknown signer", signature.Time, signature.Reason, SignatureIntegrity.Altered, SignatureTrust.Unknown, "the signature data is damaged.", changedAfter);
            }

            var signerInfo = cms.SignerInfos.Count > 0 ? cms.SignerInfos[0] : null;
            var certificate = signerInfo?.Certificate;
            var name = certificate?.GetNameInfo(X509NameType.SimpleName, false) is { Length: > 0 } simple ? simple : "Unknown signer";
            var signedAt = SigningTime(signerInfo) ?? signature.Time;
            var intact = false;
            try
            {
                cms.CheckSignature(verifySignatureOnly: true);

                // The old SHA-1 form signs a digest of the bytes instead of the bytes themselves.
                intact = signature.SubFilter != "adbe.pkcs7.sha1" || cms.ContentInfo.Content.AsSpan().SequenceEqual(SHA1.HashData(signed));
            }
            catch (CryptographicException)
            {
                intact = false;
            }

            var (trust, problem) = certificate is null ? (SignatureTrust.Unknown, "the signature has no certificate.") : Trust(certificate, cms.Certificates);
            return new SignatureCheck(name, signedAt, signature.Reason, intact ? SignatureIntegrity.Intact : SignatureIntegrity.Altered, trust, problem, changedAfter);
        }

        private static (SignatureTrust, string) Trust(X509Certificate2 certificate, X509Certificate2Collection extra)
        {
            if (!Structure.CertificateUsage.IsMeantForSigning(certificate))
            {
                return (SignatureTrust.Unknown, "the certificate isn't meant for signing documents.");
            }

            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.ExtraStore.AddRange(extra);
            if (chain.Build(certificate))
            {
                return (SignatureTrust.Trusted, string.Empty);
            }

            var statuses = chain.ChainStatus.Select(status => status.Status).ToHashSet();
            var problem = statuses.Contains(X509ChainStatusFlags.UntrustedRoot) || statuses.Contains(X509ChainStatusFlags.PartialChain)
                ? "the certificate wasn't issued by an authority this computer trusts (for example, a certificate the signer made themselves)."
                : statuses.Contains(X509ChainStatusFlags.NotTimeValid)
                    ? "the certificate has expired or isn't valid yet."
                    : "the certificate couldn't be verified.";
            return (SignatureTrust.Unknown, problem);
        }

        private static DateTimeOffset? SigningTime(SignerInfo? signer)
        {
            foreach (var attribute in signer?.SignedAttributes ?? new CryptographicAttributeObjectCollection())
            {
                foreach (var value in attribute.Values)
                {
                    if (value is Pkcs9SigningTime time)
                    {
                        return new DateTimeOffset(DateTime.SpecifyKind(time.SigningTime, DateTimeKind.Utc));
                    }
                }
            }

            return null;
        }

        /// <summary>The signature without the zero padding that fills the rest of its reserved space.</summary>
        private static byte[] Trim(byte[] contents)
        {
            // A DER sequence states its own length, so anything after it is padding. BER's indefinite length (0x80)
            // ends with its own end marker instead, and the decoder stops there by itself.
            if (contents.Length > 4 && contents[0] == 0x30 && contents[1] != 0x80)
            {
                var lengthByte = contents[1];
                long length = lengthByte < 0x80 ? lengthByte : 0;
                var header = 2;
                if (lengthByte >= 0x80)
                {
                    var count = lengthByte & 0x7F;
                    for (var i = 0; i < count && 2 + i < contents.Length; i++)
                    {
                        length = (length << 8) | contents[2 + i];
                    }

                    header += count;
                }

                var total = header + length;
                if (total > 0 && total <= contents.Length)
                {
                    return contents[..(int)total];
                }
            }

            return contents;
        }

        private static List<RawSignature> ReadSignatures(IntPtr document)
        {
            var result = new List<RawSignature>();
            var count = PdfiumNative.FPDF_GetSignatureCount(document);
            for (var i = 0; i < count; i++)
            {
                var signature = PdfiumNative.FPDF_GetSignatureObject(document, i);
                if (signature == IntPtr.Zero)
                {
                    continue;
                }

                var contents = Bytes((buffer, length) => PdfiumNative.FPDFSignatureObj_GetContents(signature, buffer, length));
                var rangeLength = (int)PdfiumNative.FPDFSignatureObj_GetByteRange(signature, null, new CULong(0)).Value;
                var range = new int[rangeLength];
                if (rangeLength > 0)
                {
                    PdfiumNative.FPDFSignatureObj_GetByteRange(signature, range, new CULong((nuint)rangeLength));
                }

                var subFilter = Encoding.ASCII.GetString(Bytes((buffer, length) => PdfiumNative.FPDFSignatureObj_GetSubFilter(signature, buffer, length))).TrimEnd('\0');
                var reason = Encoding.Unicode.GetString(Bytes((buffer, length) => PdfiumNative.FPDFSignatureObj_GetReason(signature, buffer, length))).TrimEnd('\0');
                var time = Encoding.ASCII.GetString(Bytes((buffer, length) => PdfiumNative.FPDFSignatureObj_GetTime(signature, buffer, length))).TrimEnd('\0');
                result.Add(new RawSignature(contents, range, subFilter, reason, PdfDateParser.Parse(time)));
            }

            return result;
        }

        private static byte[] Bytes(Func<byte[]?, CULong, CULong> read)
        {
            var length = (int)read(null, new CULong(0)).Value;
            if (length <= 0)
            {
                return Array.Empty<byte>();
            }

            var buffer = new byte[length];
            read(buffer, new CULong((nuint)length));
            return buffer;
        }
    }
}
