using PdfPro9000.Domain.Models;

namespace PdfPro9000.Services.Printing
{
    /// <summary>
    /// What to print: the printer, the zero-based pages in order, how many copies, and the layout and printer options.
    /// </summary>
    public sealed record PrintRequest(string Printer, IReadOnlyList<int> Pages, int Copies, PrintOptions Options);
}
