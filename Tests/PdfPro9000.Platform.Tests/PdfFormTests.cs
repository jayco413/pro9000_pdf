using System.Text;
using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfFormTests
    {
        [Fact]
        public async Task TypingIntoAField_IsSavedAsItsValue()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.SimpleForm());
            Assert.True(document.HasForm);
            var inField = new PdfPoint(150, 615);
            Assert.True(await document.HasFormFieldAtAsync(0, inField));
            Assert.False(await document.HasFormFieldAtAsync(0, new PdfPoint(500, 100)));

            await document.FormMouseAsync(0, FormMouseAction.Down, inField, FormKeyModifiers.None);
            await document.FormMouseAsync(0, FormMouseAction.Up, inField, FormKeyModifiers.None);
            await document.FormTextAsync(0, "Jay", FormKeyModifiers.None);
            var saved = await document.SaveAsync();

            var text = Encoding.Latin1.GetString(saved);
            Assert.True(text.Contains("(Jay)", StringComparison.Ordinal) || text.Contains("FEFF004A00610079", StringComparison.OrdinalIgnoreCase), "The field value should be written to the file.");
        }

        [Fact]
        public async Task CommittingATypedValue_ReportsAFormChange()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.SimpleForm());
            var inField = new PdfPoint(150, 615);
            await document.FormMouseAsync(0, FormMouseAction.Down, inField, FormKeyModifiers.None);
            await document.FormMouseAsync(0, FormMouseAction.Up, inField, FormKeyModifiers.None);
            Assert.False(document.TakeFormChanged());

            await document.FormTextAsync(0, "Jay", FormKeyModifiers.None);
            await document.FormKillFocusAsync();

            Assert.True(document.TakeFormChanged());
            Assert.False(document.TakeFormChanged());
        }

        [Fact]
        public async Task Backspace_EditsTheFocusedField()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.SimpleForm());
            var inField = new PdfPoint(150, 615);
            await document.FormMouseAsync(0, FormMouseAction.Down, inField, FormKeyModifiers.None);
            await document.FormMouseAsync(0, FormMouseAction.Up, inField, FormKeyModifiers.None);
            await document.FormTextAsync(0, "Jayx", FormKeyModifiers.None);

            await document.FormKeyAsync(0, 0x08, FormKeyModifiers.None);
            var saved = Encoding.Latin1.GetString(await document.SaveAsync());

            Assert.True(saved.Contains("(Jay)", StringComparison.Ordinal) || saved.Contains("FEFF004A00610079", StringComparison.OrdinalIgnoreCase));
        }
    }
}
