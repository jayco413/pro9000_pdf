namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// The built-in rubber stamps. Each is written with the standard stamp name (PDF 32000-1 table 181), so other
    /// readers know which stamp it is.
    /// </summary>
    public enum StampKind
    {
        /// <summary>"Approved".</summary>
        Approved,
        /// <summary>"Not Approved".</summary>
        NotApproved,
        /// <summary>"Draft".</summary>
        Draft,
        /// <summary>"Final".</summary>
        Final,
        /// <summary>"Confidential".</summary>
        Confidential,
        /// <summary>"For Comment".</summary>
        ForComment,
    }
}
