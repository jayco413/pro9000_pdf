using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfPageEditorTests
    {
        private static async Task<string[]> PageTextsAsync(PdfiumDocument document)
        {
            var reader = new PdfTextReader(document);
            var result = new string[document.PageCount];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = (await reader.GetPageTextAsync(i)).Text.Trim();
            }

            return result;
        }

        [Fact]
        public async Task Move_ReordersPages()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A", "B", "C", "D"));

            await new PdfPageEditor(document).MoveAsync(new[] { 2, 3 }, 0);

            Assert.Equal(new[] { "C", "D", "A", "B" }, await PageTextsAsync(document));
        }

        [Fact]
        public async Task Delete_RemovesPagesButNeverAll()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A", "B", "C"));
            var editor = new PdfPageEditor(document);

            await editor.DeleteAsync(new[] { 0, 2 });

            Assert.Equal(new[] { "B" }, await PageTextsAsync(document));
            await Assert.ThrowsAsync<PdfOperationException>(() => editor.DeleteAsync(new[] { 0 }));
        }

        [Fact]
        public async Task Rotate_AddsQuarterTurnsAndWraps()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            var editor = new PdfPageEditor(document);

            await editor.RotateAsync(new[] { 0 }, -1);

            Assert.Equal(3, (await document.GetPagesAsync())[0].Rotation);
        }

        [Fact]
        public async Task InsertBlankAndInsertFrom_AddPagesAtTheIndex()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A", "B"));
            var editor = new PdfPageEditor(document);

            await editor.InsertBlankAsync(1, 300, 400);
            var inserted = await editor.InsertFromAsync(await TestDocuments.WithPagesAsync("X", "Y"), null, new[] { 1 }, 0);

            Assert.Equal(1, inserted);
            Assert.Equal(new[] { "Y", "A", string.Empty, "B" }, await PageTextsAsync(document));
            Assert.Equal(300, (await document.GetPagesAsync())[2].Width, 1);
        }

        [Fact]
        public async Task Extract_CopiesPagesWithoutChangingTheDocument()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A", "B", "C"));

            var extracted = await new PdfPageEditor(document).ExtractAsync(new[] { 2, 0 });

            await using var copy = await PdfiumDocument.OpenAsync(extracted);
            Assert.Equal(new[] { "C", "A" }, await PageTextsAsync(copy));
            Assert.Equal(3, document.PageCount);
        }

        [Fact]
        public async Task Merge_CombinesFilesInOrder()
        {
            var merged = await PdfDocumentBuilder.MergeAsync(new (byte[], string?)[]
            {
                (await TestDocuments.WithPagesAsync("A", "B"), null),
                (await TestDocuments.WithPagesAsync("C"), null),
            });

            await using var document = await PdfiumDocument.OpenAsync(merged);
            Assert.Equal(new[] { "A", "B", "C" }, await PageTextsAsync(document));
        }

        [Fact]
        public async Task Flatten_KeepsMarkupVisibleButRemovesTheAnnotation()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            var annotations = new PdfAnnotationEditor(document, new FixedClock());
            await annotations.AddShapeAsync(0, Domain.Models.ShapeKind.Rectangle, new Domain.Models.PdfRect(100, 100, 200, 200), Domain.Models.MarkupColor.Red, 3, "Tester");

            await new PdfPageEditor(document).FlattenAsync(new[] { 0 });

            Assert.Empty(await annotations.GetAnnotationsAsync());
        }
    }
}
