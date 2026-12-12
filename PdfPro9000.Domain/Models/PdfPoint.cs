namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A point in PDF page space: points (1/72 inch), origin at the bottom-left, y growing upwards.
    /// </summary>
    public readonly record struct PdfPoint(double X, double Y);
}
