using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfContentEditorTests
    {
        private const string Content = "BT /F1 12 Tf 72 700 Td (Hello) Tj ET BT /F1 12 Tf 106 700 Td (world) Tj ET q 100 0 0 50 300 400 cm /Im1 Do Q";

        [Fact]
        public async Task ListsLinesOfTextAndImages()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));

            var items = await new PdfContentEditor(document).GetItemsAsync(0);

            var text = Assert.Single(items, i => i.Kind == ContentItemKind.Text);
            Assert.Equal("Hello world", text.Text);
            Assert.Equal(new[] { 0, 1 }, text.ObjectIndices);
            var image = Assert.Single(items, i => i.Kind == ContentItemKind.Image);
            Assert.Equal(new PdfRect(300, 400, 400, 450), image.Bounds);
        }

        [Fact]
        public async Task ReplacingText_KeepsTheFontWhenItCan_AndSurvivesSaving()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));
            var editor = new PdfContentEditor(document);
            var line = (await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Text);

            var kept = await editor.ReplaceTextAsync(line, "Goodbye there");

            Assert.True(kept);
            await using var reopened = await PdfiumDocument.OpenAsync(await document.SaveAsync());
            Assert.Contains("Goodbye there", (await new PdfTextReader(reopened).GetPageTextAsync(0)).Text, StringComparison.Ordinal);
            Assert.DoesNotContain("world", (await new PdfTextReader(reopened).GetPageTextAsync(0)).Text, StringComparison.Ordinal);
            var after = Assert.Single(await new PdfContentEditor(reopened).GetItemsAsync(0), i => i.Kind == ContentItemKind.Text);
            Assert.InRange(after.Bounds.Left, 71.5, 74);
        }

        [Fact]
        public async Task LettersTheFontCantShow_SwitchToAFontThatCan()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));
            var editor = new PdfContentEditor(document);
            var line = (await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Text);

            if (PdfFontLoader.UnicodeFont("\u03A9mega") is null)
            {
                // With no Unicode font installed there is no font for Greek, and the edit is refused.
                await Assert.ThrowsAsync<PdfOperationException>(() => editor.ReplaceTextAsync(line, "\u03A9mega"));
                return;
            }

            var kept = await editor.ReplaceTextAsync(line, "\u03A9mega");

            Assert.False(kept);
            Assert.Contains("\u03A9mega", (await new PdfTextReader(document).GetPageTextAsync(0)).Text, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RepeatedUnicodeEdits_EmbedTheFontOnce()
        {
            if (PdfFontLoader.UnicodeFont("\u03A9mega") is not { } font)
            {
                return;
            }

            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));
            var editor = new PdfContentEditor(document);
            await editor.ReplaceTextAsync((await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Text), "\u03A9mega");
            var once = (await document.SaveAsync()).Length;

            await editor.ReplaceTextAsync((await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Text), "\u03A9mega 2");
            var twice = (await document.SaveAsync()).Length;

            Assert.True(twice - once < font.Length / 4, $"The second edit added {twice - once} bytes; the font is {font.Length}.");
        }

        [Fact]
        public async Task LettersNoFontCanShow_AreRefused_AndTheLineIsLeftAsItWas()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));
            var editor = new PdfContentEditor(document);
            var line = (await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Text);

            await Assert.ThrowsAsync<PdfOperationException>(() => editor.ReplaceTextAsync(line, "\u4E2D\u6587"));

            Assert.Equal(line, (await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Text));
            await using var reopened = await PdfiumDocument.OpenAsync(await document.SaveAsync());
            Assert.Contains("Hello", (await new PdfTextReader(reopened).GetPageTextAsync(0)).Text, StringComparison.Ordinal);
        }

        [Fact]
        public async Task MovingAndResizing_PutsTheItemInItsNewBox()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));
            var editor = new PdfContentEditor(document);
            var image = (await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Image);

            await editor.MoveAsync(image, new PdfRect(100, 100, 300, 200));

            var moved = (await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Image);
            Assert.Equal(new PdfRect(100, 100, 300, 200), moved.Bounds);
        }

        [Fact]
        public async Task DeletingAndReplacingImages()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));
            var editor = new PdfContentEditor(document);
            var image = (await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Image);
            var square = new PageImage(new RenderedPage(Enumerable.Repeat((byte)200, 50 * 50 * 4).ToArray(), 50, 50, 200), 72, 72);

            await editor.ReplaceImageAsync(image, square);
            var replaced = (await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Image);
            Assert.Equal(new PdfRect(325, 400, 375, 450), replaced.Bounds);

            await editor.DeleteAsync(replaced);
            Assert.DoesNotContain(await editor.GetItemsAsync(0), i => i.Kind == ContentItemKind.Image);
        }

        [Fact]
        public async Task AnItemFromBeforeAChange_IsRefused()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));
            var editor = new PdfContentEditor(document);
            var items = await editor.GetItemsAsync(0);
            await editor.DeleteAsync(items.First(i => i.Kind == ContentItemKind.Text));

            await Assert.ThrowsAsync<PdfOperationException>(() => editor.MoveAsync(items.First(i => i.Kind == ContentItemKind.Image), new PdfRect(0, 0, 10, 10)));
        }

        [Fact]
        public async Task EmptyText_RemovesTheLine()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(Content));
            var editor = new PdfContentEditor(document);

            await editor.ReplaceTextAsync((await editor.GetItemsAsync(0)).First(i => i.Kind == ContentItemKind.Text), "  ");

            Assert.DoesNotContain(await editor.GetItemsAsync(0), i => i.Kind == ContentItemKind.Text);
        }

        [Fact]
        public async Task CanDraw_RefusesLettersTheFontOnlyHasABoxFor()
        {
            if (PdfFontLoader.UnicodeFont("Ab") is not { } data)
            {
                return;
            }

            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("A"));
            var (letters, missing) = await document.Thread.InvokeAsync(() =>
            {
                var font = PdfiumNative.FPDFText_LoadFont(document.Handle, data, (uint)data.Length, PdfiumNative.FontTrueType, 1);
                try
                {
                    // U+E123 is in the private use area, which none of the fonts used for this covers.
                    return (PdfContentEditor.CanDraw(font, "Ab"), PdfContentEditor.CanDraw(font, "A\uE123"));
                }
                finally
                {
                    PdfiumNative.FPDFFont_Close(font);
                }
            });

            Assert.True(letters);
            Assert.False(missing);
        }

        [Fact]
        public async Task ACroppedImage_IsOutlinedWhereItShows_AndItsCropMovesWithIt()
        {
            // A 200-point picture cropped to the 100-point square (150, 150)-(250, 250).
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("q 150 150 100 100 re W n 200 0 0 200 100 100 cm /Im1 Do Q"));
            var editor = new PdfContentEditor(document);
            var image = (await editor.GetItemsAsync(0)).Single(i => i.Kind == ContentItemKind.Image);

            Assert.Equal(new PdfRect(150, 150, 250, 250), image.Bounds);

            await editor.MoveAsync(image, new PdfRect(350, 450, 450, 550));
            await using var reopened = await PdfiumDocument.OpenAsync(await document.SaveAsync());
            var moved = (await new PdfContentEditor(reopened).GetItemsAsync(0)).Single(i => i.Kind == ContentItemKind.Image);

            Assert.Equal(350, moved.Bounds.Left, 1);
            Assert.Equal(450, moved.Bounds.Bottom, 1);
            Assert.Equal(450, moved.Bounds.Right, 1);
            Assert.Equal(550, moved.Bounds.Top, 1);
        }
    }
}
