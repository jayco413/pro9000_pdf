namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Where to draw a line of text in page space: its baseline origin and its angle.
    /// </summary>
    /// <param name="Origin">Start of the baseline in page space.</param>
    /// <param name="AngleDegrees">Counter-clockwise rotation in page space, in degrees.</param>
    public readonly record struct TextPlacement(PdfPoint Origin, double AngleDegrees);
}
