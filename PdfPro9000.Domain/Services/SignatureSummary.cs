using System.Globalization;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>Plain-language descriptions of signature checks.</summary>
    public static class SignatureSummary
    {
        /// <summary>One line for the bar above a signed document.</summary>
        public static string Headline(IReadOnlyList<SignatureCheck> checks)
        {
            ArgumentNullException.ThrowIfNull(checks);
            if (checks.Count == 0)
            {
                return string.Empty;
            }

            var count = checks.Count == 1 ? "This document is signed" : $"This document has {checks.Count} signatures";
            if (checks.Any(c => c.Integrity == SignatureIntegrity.Altered))
            {
                return $"{count}, but at least one signed part was changed after signing.";
            }

            if (checks.Any(c => c.Integrity == SignatureIntegrity.Unknown))
            {
                return $"{count}. At least one signature couldn't be checked.";
            }

            return checks.All(c => c.Trust == SignatureTrust.Trusted)
                ? $"{count}, and the signed content is unchanged."
                : $"{count}. The signed content is unchanged, but at least one signer's identity can't be confirmed.";
        }

        /// <summary>A few sentences about one signature.</summary>
        public static string Describe(SignatureCheck check)
        {
            ArgumentNullException.ThrowIfNull(check);
            var lines = new List<string>
            {
                check.SignedAt is { } at
                    ? $"Signed by {check.Signer} on {at.ToLocalTime().ToString("f", CultureInfo.CurrentCulture)}."
                    : $"Signed by {check.Signer}.",
            };
            if (check.Reason.Length > 0)
            {
                lines.Add($"Reason: {check.Reason}");
            }

            lines.Add(check.Integrity switch
            {
                SignatureIntegrity.Intact => "The signed content hasn't changed since it was signed.",
                SignatureIntegrity.Altered => "The signed content was changed after it was signed, or the signature is damaged.",
                _ => "This kind of signature can't be checked here.",
            });
            if (check.Integrity == SignatureIntegrity.Intact && check.ChangedAfter)
            {
                lines.Add("The file was added to after signing (for example more signatures, comments or form entries).");
            }

            lines.Add(check.Trust == SignatureTrust.Trusted
                ? "The signer's identity is confirmed by a certificate authority this computer trusts."
                : $"The signer's identity can't be confirmed: {check.TrustProblem}");
            return string.Join("\n", lines);
        }
    }
}
