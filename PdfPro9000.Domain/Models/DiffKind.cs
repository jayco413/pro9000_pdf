namespace PdfPro9000.Domain.Models
{
    /// <summary>What a step of a sequence diff does to turn the first sequence into the second.</summary>
    public enum DiffKind
    {
        /// <summary>Items that are the same in both sequences.</summary>
        Equal,
        /// <summary>Items only in the first sequence.</summary>
        Delete,
        /// <summary>Items only in the second sequence.</summary>
        Insert,
    }
}
