namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// One step of a difference between sequences A and B: items <c>[AStart, AEnd)</c> of A and <c>[BStart, BEnd)</c> of
    /// B are equal, or A's were deleted, or B's were inserted.
    /// </summary>
    public readonly record struct DiffOperation(DiffKind Kind, int AStart, int AEnd, int BStart, int BEnd);
}
