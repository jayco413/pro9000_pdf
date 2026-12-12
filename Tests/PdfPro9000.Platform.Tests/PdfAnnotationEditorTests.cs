using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfAnnotationEditorTests
    {
        [Fact]
        public async Task AddedAnnotations_AreListedAndSurviveSaving()
        {
            var bytes = await TestDocuments.WithPagesAsync("Mark me up");
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var editor = new PdfAnnotationEditor(document, new FixedClock());

            await editor.AddMarkupAsync(0, MarkupKind.Highlight, new[] { new PdfRect(72, 700, 200, 720) }, MarkupColor.Yellow, "Jay", "Check this");
            await editor.AddNoteAsync(0, new PdfPoint(300, 500), "A note", MarkupColor.Yellow, "Jay");
            await editor.AddInkAsync(0, new[] { (IReadOnlyList<PdfPoint>)new[] { new PdfPoint(100, 100), new PdfPoint(150, 160) } }, MarkupColor.Blue, 2, "Jay");
            await editor.AddShapeAsync(0, ShapeKind.Ellipse, new PdfRect(300, 300, 400, 350), MarkupColor.Red, 2, "Jay");
            await editor.AddLineAsync(0, new PdfPoint(50, 50), new PdfPoint(150, 50), true, MarkupColor.Red, 2, "Jay");

            await using var reopened = await PdfiumDocument.OpenAsync(await document.SaveAsync());
            var listed = await new PdfAnnotationEditor(reopened, new FixedClock()).GetAnnotationsAsync();

            Assert.Equal(new[] { "Highlight", "Note", "Drawing", "Ellipse", "Drawing" }, listed.Select(a => a.Subtype));
            Assert.Equal("Check this", listed[0].Contents);
            Assert.All(listed, a => Assert.Equal("Jay", a.Author));
        }

        [Fact]
        public async Task Remove_DeletesTheAnnotation()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            var editor = new PdfAnnotationEditor(document, new FixedClock());
            await editor.AddNoteAsync(0, new PdfPoint(100, 100), "One", MarkupColor.Yellow, "Jay");
            await editor.AddNoteAsync(0, new PdfPoint(200, 100), "Two", MarkupColor.Yellow, "Jay");

            await editor.RemoveAsync(0, 0);

            Assert.Equal("Two", Assert.Single(await editor.GetAnnotationsAsync()).Contents);
        }

        [Fact]
        public async Task SetContents_ChangesTheCommentText()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            var editor = new PdfAnnotationEditor(document, new FixedClock());
            await editor.AddNoteAsync(0, new PdfPoint(100, 100), "Before", MarkupColor.Yellow, "Jay");

            await editor.SetContentsAsync(0, 0, "After");

            Assert.Equal("After", Assert.Single(await editor.GetAnnotationsAsync()).Contents);
        }

        [Fact]
        public async Task Highlight_IsDrawnWhenRendered()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            await new PdfAnnotationEditor(document, new FixedClock()).AddMarkupAsync(0, MarkupKind.Highlight, new[] { new PdfRect(300, 300, 400, 320) }, new MarkupColor(255, 235, 59), "Jay");

            var page = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 612, 792), new RenderOptions());

            // Center of the highlight: 350 pt across, 792 - 310 pt down. Yellow has full red and green, little blue.
            var i = ((792 - 310) * page.Stride) + (350 * 4);
            Assert.True(page.Pixels[i] < 128 && page.Pixels[i + 1] > 200 && page.Pixels[i + 2] > 200, "Expected yellow under the highlight.");
        }
    }
}
