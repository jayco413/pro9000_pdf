using System.Text;
using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfFormScriptTests
    {
        [Fact]
        public async Task CalculatedField_UpdatesWhenItsInputsChange()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.CalculatingForm());

            await TypeIntoAsync(document, new PdfPoint(150, 615), "2");
            await TypeIntoAsync(document, new PdfPoint(150, 565), "3.5");
            var saved = Encoding.Latin1.GetString(await document.SaveAsync());

            // The Total field's calculation script added A and B.
            Assert.Matches(@"/T\s*\(Total\)[^>]*/V\s*\(5\.5\)", saved);
        }

        private static async Task TypeIntoAsync(PdfiumDocument document, PdfPoint point, string text)
        {
            await document.FormMouseAsync(0, FormMouseAction.Down, point, FormKeyModifiers.None);
            await document.FormMouseAsync(0, FormMouseAction.Up, point, FormKeyModifiers.None);
            await document.FormTextAsync(0, text, FormKeyModifiers.None);
            await document.FormKillFocusAsync();
        }
    }
}
