namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// What checking one digital signature found.
    /// </summary>
    /// <param name="Signer">The signer's name from their certificate.</param>
    /// <param name="SignedAt">When it was signed, when the signature says.</param>
    /// <param name="Reason">The reason the signer gave, if any.</param>
    /// <param name="Integrity">Whether the signed content is unchanged.</param>
    /// <param name="Trust">Whether the signer's identity is vouched for.</param>
    /// <param name="TrustProblem">Why the identity isn't trusted, in a few words; empty when trusted.</param>
    /// <param name="ChangedAfter">True when the file was added to after this signature (later signatures, comments, form
    /// entries); the signed part itself is unaffected.</param>
    public sealed record SignatureCheck(string Signer, DateTimeOffset? SignedAt, string Reason, SignatureIntegrity Integrity, SignatureTrust Trust, string TrustProblem, bool ChangedAfter);
}
