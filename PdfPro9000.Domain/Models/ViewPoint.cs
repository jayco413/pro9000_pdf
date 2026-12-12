namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A point on a displayed page, in device-independent units, origin at the page's top-left.
    /// </summary>
    public readonly record struct ViewPoint(double X, double Y);
}
