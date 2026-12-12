namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Settings for a text watermark drawn across the middle of each page.
    /// </summary>
    /// <param name="Text">Watermark text.</param>
    /// <param name="FontSize">Font size in points.</param>
    /// <param name="Angle">Counter-clockwise angle on the displayed page, in degrees.</param>
    /// <param name="Color">Text color; its alpha sets the opacity.</param>
    public sealed record WatermarkOptions(string Text, double FontSize, double Angle, MarkupColor Color);
}
