namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// How a page is rendered.
    /// </summary>
    /// <param name="IncludeForms">Draw interactive form fields with their current values and focus.</param>
    /// <param name="ForPrinting">Use print appearances and hide annotations marked not to print.</param>
    /// <param name="Grayscale">Render in shades of gray.</param>
    public sealed record RenderOptions(bool IncludeForms = true, bool ForPrinting = false, bool Grayscale = false);
}
