namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Something on a page that can be edited in place: a line of text (one or more text objects) or an image.
    /// </summary>
    /// <param name="PageIndex">The page it is on.</param>
    /// <param name="Kind">Text or image.</param>
    /// <param name="ObjectIndices">The page objects it is made of, by their index in the page's content.</param>
    /// <param name="Bounds">Its box in page space.</param>
    /// <param name="Text">For text, what it says.</param>
    public sealed record ContentItem(int PageIndex, ContentItemKind Kind, IReadOnlyList<int> ObjectIndices, PdfRect Bounds, string Text)
    {
        /// <summary>Equal when both are the same item: compares the object indices by content, not by list reference as a record would.</summary>
        public bool Equals(ContentItem? other) =>
            other is not null && PageIndex == other.PageIndex && Kind == other.Kind && ObjectIndices.SequenceEqual(other.ObjectIndices) && Bounds == other.Bounds && Text == other.Text;

        /// <summary>A hash consistent with <see cref="Equals(ContentItem)"/>, using only the first object index.</summary>
        public override int GetHashCode() => HashCode.Combine(PageIndex, Kind, ObjectIndices.Count > 0 ? ObjectIndices[0] : -1, Bounds);
    }
}
