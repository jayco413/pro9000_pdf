namespace PdfPro9000.Domain.Models
{
    /// <summary>Where one widget of a form field is, whatever kind of field it is.</summary>
    /// <param name="Name">The field's full name.</param>
    /// <param name="PageIndex">The zero-based page the widget is on.</param>
    /// <param name="Rect">The widget's rectangle, in page points.</param>
    public sealed record FormFieldPlace(string Name, int PageIndex, PdfRect Rect);
}
