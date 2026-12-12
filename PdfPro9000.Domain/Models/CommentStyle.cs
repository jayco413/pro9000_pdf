namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A new look for an existing comment. Text size applies only to text boxes and callouts.
    /// </summary>
    /// <param name="Color">Line, highlight or note color; the border color of a text box.</param>
    /// <param name="LineWidth">Line width in points for shapes, drawings, clouds and text box borders.</param>
    /// <param name="Opacity">From 0.1 (faint) to 1 (solid).</param>
    /// <param name="TextColor">Text color of a text box or callout.</param>
    /// <param name="FontSize">Text size of a text box or callout.</param>
    public sealed record CommentStyle(MarkupColor Color, double LineWidth, double Opacity, MarkupColor TextColor, double FontSize);
}
