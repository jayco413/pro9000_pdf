using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>Finds where a flat form expects input on every page, with names unique across the document.</summary>
    public static class PdfFormDetection
    {
        /// <param name="document">The document to look through.</param>
        /// <param name="existing">
        /// Where its fields already are, buttons and signature fields included: nothing is added over them and their
        /// names stay unique.
        /// </param>
        /// <param name="cancellationToken">Stops between pages.</param>
        public static async Task<IReadOnlyList<FormFieldSpec>> DetectAsync(PdfiumDocument document, IReadOnlyList<FormFieldPlace> existing, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(document);
            ArgumentNullException.ThrowIfNull(existing);
            var pages = await document.GetPagesAsync();
            var text = new PdfTextReader(document);
            var shapes = new PdfPageGeometryReader(document);
            var taken = new HashSet<string>(existing.Select(f => f.Name), StringComparer.Ordinal);
            var result = new List<FormFieldSpec>();
            foreach (var page in pages)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var found = FormFieldDetector.Detect(
                    await text.GetPageTextAsync(page.Index),
                    await shapes.ReadAsync(page.Index),
                    existing.Where(f => f.PageIndex == page.Index).Select(f => f.Rect).ToList(),
                    (page.Width, page.Height));
                foreach (var field in found)
                {
                    var name = FormFieldNamer.Unique(field.Name, taken);
                    taken.Add(name);
                    result.Add(field with { Name = name });
                }
            }

            return result;
        }
    }
}
