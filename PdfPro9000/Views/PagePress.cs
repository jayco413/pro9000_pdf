using Avalonia;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Views
{
    /// <summary>
    /// A mouse press on a page: where it happened and how many clicks it was.
    /// </summary>
    public sealed record PagePress(int PageIndex, Point Local, PdfPoint Pdf, int ClickCount);
}
