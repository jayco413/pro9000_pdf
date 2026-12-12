using PdfPro9000.Domain.Models;

namespace PdfPro9000.Views
{
    /// <summary>
    /// An area marked for redaction that hasn't been applied yet.
    /// </summary>
    public sealed record PendingRedaction(int PageIndex, PdfRect Rect);
}
