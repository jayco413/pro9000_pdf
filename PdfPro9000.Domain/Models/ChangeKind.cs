namespace PdfPro9000.Domain.Models
{
    /// <summary>What kind of difference a document comparison found.</summary>
    public enum ChangeKind
    {
        /// <summary>Text only in the newer document.</summary>
        Added,

        /// <summary>Text only in the older document.</summary>
        Deleted,

        /// <summary>Text that differs between the two.</summary>
        Changed,

        /// <summary>Something that looks different where the text is the same: pictures, drawings, layout.</summary>
        Appearance,
    }
}
