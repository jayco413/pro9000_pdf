namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Shape annotations drawn by dragging.
    /// </summary>
    public enum ShapeKind
    {
        /// <summary>A rectangle.</summary>
        Rectangle,
        /// <summary>An ellipse.</summary>
        Ellipse,
        /// <summary>A straight line.</summary>
        Line,
        /// <summary>A straight line with an arrowhead at its end.</summary>
        Arrow,
    }
}
