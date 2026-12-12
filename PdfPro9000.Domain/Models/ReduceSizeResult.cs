namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// The outcome of reducing a document's size.
    /// </summary>
    /// <param name="Bytes">The smaller document, or the original when nothing could be saved.</param>
    /// <param name="OriginalLength">The document's size before, in bytes.</param>
    /// <param name="ImagesResampled">How many images were scaled down or recompressed.</param>
    public sealed record ReduceSizeResult(byte[] Bytes, long OriginalLength, int ImagesResampled)
    {
        /// <summary>True when the result is smaller than the original.</summary>
        public bool IsSmaller => Bytes.LongLength < OriginalLength;
    }
}
