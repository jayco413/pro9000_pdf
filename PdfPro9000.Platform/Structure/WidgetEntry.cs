using PdfPro9000.Domain.Models;
using PdfSharp.Pdf;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>One widget of a form field as <see cref="PdfFormFieldWriter"/> read it.</summary>
    /// <param name="Info">What the field is and where this widget sits.</param>
    /// <param name="Field">The field's dictionary (the widget's own, when field and widget are merged).</param>
    /// <param name="Widget">The widget annotation's dictionary.</param>
    internal sealed record WidgetEntry(FormFieldInfo Info, PdfDictionary Field, PdfDictionary Widget);
}
