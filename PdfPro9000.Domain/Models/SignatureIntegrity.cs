namespace PdfPro9000.Domain.Models
{
    /// <summary>Whether a signed document's signed bytes are unchanged since signing.</summary>
    public enum SignatureIntegrity
    {
        /// <summary>The signed bytes are exactly what was signed.</summary>
        Intact,

        /// <summary>The signed bytes changed after signing, or the signature doesn't match them.</summary>
        Altered,

        /// <summary>The signature is in a form this program can't check.</summary>
        Unknown,
    }
}
