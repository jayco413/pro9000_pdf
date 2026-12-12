using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfComparerTests
    {
        private const string Words = "BT /F1 18 Tf 72 700 Td ({0}) Tj ET";

        [Fact]
        public async Task FindsChangedWordsAndGraphics()
        {
            var older = TestDocuments.ContentPage(string.Format(Words, "Alpha Beta Gamma") + " 0 g 100 300 50 50 re f");
            var newer = TestDocuments.ContentPage(string.Format(Words, "Alpha Delta Gamma") + " 0 g 300 300 50 50 re f");

            var changes = await PdfComparer.CompareAsync(older, null, newer, null);

            var changed = Assert.Single(changes, c => c.Kind == ChangeKind.Changed);
            Assert.Equal(("Beta", "Delta"), (changed.OldText, changed.NewText));
            var looks = changes.Where(c => c.Kind == ChangeKind.Appearance).SelectMany(c => c.NewAreas).ToList();
            Assert.Equal(2, looks.Count);
            Assert.Contains(looks, a => a.Rect.Left <= 100 && a.Rect.Right >= 150 && a.Rect.Bottom <= 300 && a.Rect.Top >= 350);
            Assert.Contains(looks, a => a.Rect.Left <= 300 && a.Rect.Right >= 350);
        }

        [Fact]
        public async Task SameDocuments_HaveNoChanges()
        {
            var bytes = TestDocuments.ContentPage(string.Format(Words, "Alpha Beta Gamma") + " q 200 0 0 200 100 300 cm /Im1 Do Q");

            Assert.Empty(await PdfComparer.CompareAsync(bytes, null, bytes, null));
        }

        [Fact]
        public async Task MarkUp_AddsOneCommentPerDifference()
        {
            var older = TestDocuments.ContentPage(string.Format(Words, "Alpha Beta Gamma Omega") + " 0 g 100 300 50 50 re f");
            var newer = TestDocuments.ContentPage(string.Format(Words, "Alpha Delta Gamma Omega more") + " 0 g 300 300 50 50 re f");
            var changes = await PdfComparer.CompareAsync(older, null, newer, null);

            var marked = await new PdfComparer(new FixedClock()).MarkUpAsync(newer, null, changes, "Compare");

            await using var document = await PdfiumDocument.OpenAsync(marked);
            var comments = await new PdfAnnotationEditor(document, new FixedClock()).GetAnnotationsAsync();
            Assert.Contains(comments, c => c.Contents.Contains("Changed from “Beta” to “Delta”", StringComparison.Ordinal));
            Assert.Contains(comments, c => c.Contents.Contains("Added: “more”", StringComparison.Ordinal));
            Assert.Equal(2, comments.Count(c => c.Contents == "Looks different"));
        }
    }
}
