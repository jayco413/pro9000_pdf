namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How a text box or callout looks.
    /// </summary>
    /// <param name="FontSize">Text size in points.</param>
    /// <param name="TextColor">Text color.</param>
    /// <param name="BorderColor">Border and callout line color; null for no border.</param>
    /// <param name="FillColor">Background; null for none.</param>
    /// <param name="BorderWidth">Border and callout line width in points.</param>
    public sealed record TextBoxStyle(double FontSize, MarkupColor TextColor, MarkupColor? BorderColor, MarkupColor? FillColor, double BorderWidth = 1)
    {
        /// <summary>12 point black text with a thin red border, on no background.</summary>
        public static TextBoxStyle Default { get; } = new(12, MarkupColor.Black, MarkupColor.Red, null);
    }
}
