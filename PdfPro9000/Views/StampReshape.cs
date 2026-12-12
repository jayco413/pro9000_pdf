using PdfPro9000.Domain.Models;

namespace PdfPro9000.Views
{
    /// <summary>A placed signature or image that was moved or resized on the page.</summary>
    /// <param name="Annotation">The stamp as it was before the change.</param>
    /// <param name="Rect">Its new rectangle in page space.</param>
    public sealed record StampReshape(AnnotationInfo Annotation, PdfRect Rect);
}
