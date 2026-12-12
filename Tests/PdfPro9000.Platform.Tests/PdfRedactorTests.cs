using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    public class PdfRedactorTests
    {
        [Fact]
        public async Task Text_RemovesOnlyTheMarkedWord()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("BT /F1 24 Tf 72 700 Td (Alpha Secret Omega) Tj ET"));
            var before = await new PdfTextReader(document).GetPageTextAsync(0);

            var method = await new PdfRedactor(document).RedactAsync(0, Marks(before, "Secret"), 72);

            Assert.Equal(RedactionMethod.KeptText, method);
            var after = await new PdfTextReader(document).GetPageTextAsync(0);
            Assert.DoesNotContain("Secret", after.Text);
            Assert.Contains("Alpha", after.Text);
            Assert.Contains("Omega", after.Text);
            AssertSamePlace(before, after, "Omega");
            Assert.True(await DarkAtAsync(document, Marks(before, "Secret")[0]));

            // It survives saving: the removed text is gone from the file itself.
            await using var saved = await PdfiumDocument.OpenAsync(await document.SaveAsync());
            var reopened = await new PdfTextReader(saved).GetPageTextAsync(0);
            Assert.DoesNotContain("Secret", reopened.Text);
            Assert.Contains("Omega", reopened.Text);
        }

        [Fact]
        public async Task SavedFile_HoldsNoTraceOfTheRedactedText()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("BT /F1 24 Tf 72 700 Td (Alpha Secret Omega) Tj ET"));
            var before = await new PdfTextReader(document).GetPageTextAsync(0);

            await new PdfRedactor(document).RedactAsync(0, Marks(before, "Secret"), 72);
            var saved = await document.SaveAsync();

            Assert.False(SavedBytes.Contains(saved, "Secret"));
            Assert.True(SavedBytes.Contains(saved, "Omega"));
        }

        [Fact]
        public async Task SavedFile_HoldsNoTraceOfARedactedImage()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("q 200 0 0 200 100 300 cm /Im1 Do Q"));

            await new PdfRedactor(document).RedactAsync(0, new[] { new PdfRect(150, 350, 200, 400) }, 72);
            var saved = await document.SaveAsync();

            Assert.False(SavedBytes.Contains(saved, string.Concat(Enumerable.Repeat("808080", 50))));
        }

        [Fact]
        public async Task SavedFile_HoldsNoTraceOfAPageTurnedIntoAnImage()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("q 1 0 0 1 100 500 cm /Fm1 Do Q BT /F1 12 Tf 72 700 Td (Elsewhere) Tj ET"));
            var before = await new PdfTextReader(document).GetPageTextAsync(0);

            await new PdfRedactor(document).RedactAsync(0, Marks(before, "Inside"), 72);
            var saved = await document.SaveAsync();

            Assert.False(SavedBytes.Contains(saved, "Inside"));
            Assert.False(SavedBytes.Contains(saved, "Elsewhere"));
        }

        [Fact]
        public async Task SavedFile_OfASignedDocument_HoldsNoTraceOfTheRedactedText()
        {
            using var certificate = PdfCertificateSignatureTests.SelfSigned("Test Signer");
            var signed = await new PdfPro9000.Platform.Structure.PdfCertificateSigner(new FixedClock()).SignAsync(
                TestDocuments.ContentPage("BT /F1 24 Tf 72 700 Td (Alpha Secret Omega) Tj ET"), null, certificate, new CertificateSignatureOptions(0, null));
            await using var document = await PdfiumDocument.OpenAsync(signed);
            var before = await new PdfTextReader(document).GetPageTextAsync(0);

            await new PdfRedactor(document).RedactAsync(0, Marks(before, "Secret"), 72);
            var saved = await document.SaveAsync();

            Assert.False(SavedBytes.Contains(saved, "Secret"));
        }

        [Fact]
        public async Task AShapeCrossingAMark_TurnsThePageIntoAnImage()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("0 g 100 300 120 40 re f BT /F1 12 Tf 72 700 Td (Elsewhere) Tj ET"));

            var method = await new PdfRedactor(document).RedactAsync(0, new[] { new PdfRect(150, 290, 300, 350) }, 72);

            Assert.Equal(RedactionMethod.PageImage, method);
        }

        [Fact]
        public async Task APageSizedPathLikeOutlinedText_TurnsThePageIntoAnImage()
        {
            // One filled path of 120 small squares spread over most of the page, the way a paragraph turned into
            // outlines is one big compound path.
            var squares = string.Concat(Enumerable.Range(0, 120).Select(i => FormattableString.Invariant($"{40 + (i % 12 * 44)} {60 + (i / 12 * 70)} 8 8 re ")));
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("0 g " + squares + "f BT /F1 12 Tf 72 760 Td (Elsewhere) Tj ET"));

            var method = await new PdfRedactor(document).RedactAsync(0, new[] { new PdfRect(30, 50, 100, 90) }, 72);

            Assert.Equal(RedactionMethod.PageImage, method);
        }

        [Fact]
        public async Task ARuleCrossingAMark_StaysAndTheTextIsKept()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("0 G 1 w 72 650 m 540 650 l S BT /F1 12 Tf 72 700 Td (Elsewhere) Tj ET"));

            var method = await new PdfRedactor(document).RedactAsync(0, new[] { new PdfRect(150, 640, 300, 660) }, 72);

            Assert.Equal(RedactionMethod.KeptText, method);
        }

        [Fact]
        public async Task FilledFieldsUnderAMark_LoseTheirValues_EvenInheritedOnes()
        {
            var marks = new Dictionary<int, IReadOnlyList<PdfRect>> { [0] = new[] { new PdfRect(90, 490, 310, 640) } };

            var saved = (await PdfRedactor.ApplyToFileAsync(TestDocuments.FilledFields(), null, marks, 72)).Bytes;

            Assert.False(SavedBytes.Contains(saved, "Secret123"));
            Assert.False(SavedBytes.Contains(saved, "Hidden456"));
        }

        [Fact]
        public async Task Text_WithSpacingAndKerning_StaysInPlace()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("BT /F1 20 Tf 2 Tc 5 Tw 72 700 Td [(Alpha) -400 (Secret) -300 (Om) 150 (ega) ( tail)] TJ ET"));
            var before = await new PdfTextReader(document).GetPageTextAsync(0);

            var method = await new PdfRedactor(document).RedactAsync(0, Marks(before, "Secret"), 72);

            Assert.Equal(RedactionMethod.KeptText, method);
            var after = await new PdfTextReader(document).GetPageTextAsync(0);
            Assert.DoesNotContain("Secret", after.Text);
            AssertSamePlace(before, after, "Alpha");
            AssertSamePlace(before, after, "Omega");
            AssertSamePlace(before, after, "tail");
        }

        [Fact]
        public async Task Text_OnRotatedPage_StaysInPlace()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("BT /F1 18 Tf 0 1 -1 0 300 100 Tm (Alpha Secret Omega) Tj ET", rotate: 1));
            var before = await new PdfTextReader(document).GetPageTextAsync(0);

            Assert.Equal(RedactionMethod.KeptText, await new PdfRedactor(document).RedactAsync(0, Marks(before, "Secret"), 72));

            var after = await new PdfTextReader(document).GetPageTextAsync(0);
            Assert.DoesNotContain("Secret", after.Text);
            AssertSamePlace(before, after, "Omega");
        }

        [Fact]
        public async Task Image_PartlyMarked_IsBlackedOutOnlyThere()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("q 200 0 0 200 100 300 cm /Im1 Do Q"));
            var area = new PdfRect(150, 350, 200, 400);

            Assert.Equal(RedactionMethod.KeptText, await new PdfRedactor(document).RedactAsync(0, new[] { area }, 72));

            // The image's own pixels changed (not just covered): 50 points of 200 across 100 pixels is 25 pixels.
            var (marked, kept) = await document.Thread.InvokeAsync(() =>
            {
                var page = document.GetPage(0);
                var image = Enumerable.Range(0, PdfiumNative.FPDFPage_CountObjects(page))
                    .Select(i => PdfiumNative.FPDFPage_GetObject(page, i))
                    .Single(o => PdfiumNative.FPDFPageObj_GetType(o) == PdfiumNative.PageObjImage);
                var bitmap = PdfiumNative.FPDFImageObj_GetBitmap(image);
                try
                {
                    var stride = PdfiumNative.FPDFBitmap_GetStride(bitmap);
                    var buffer = PdfiumNative.FPDFBitmap_GetBuffer(bitmap);
                    var bytes = PdfiumNative.FPDFBitmap_GetFormat(bitmap) == 1 ? 1 : PdfiumNative.FPDFBitmap_GetFormat(bitmap) == 2 ? 3 : 4;

                    // Page (175, 375) is image pixel (37, 62) counting rows from the top; page (110, 310) is pixel (5, 95).
                    return (System.Runtime.InteropServices.Marshal.ReadByte(buffer, (62 * stride) + (37 * bytes)),
                            System.Runtime.InteropServices.Marshal.ReadByte(buffer, (95 * stride) + (5 * bytes)));
                }
                finally
                {
                    PdfiumNative.FPDFBitmap_Destroy(bitmap);
                }
            });
            Assert.Equal(0, marked);
            Assert.Equal(0x80, kept);
        }

        [Fact]
        public async Task ShapesAndImagesInsideAMark_AreRemoved()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("q 50 0 0 50 100 300 cm /Im1 Do Q 0 g 300 300 40 40 re f 400 300 100 100 re f"));
            var area = new PdfRect(90, 290, 360, 360);

            Assert.Equal(RedactionMethod.KeptText, await new PdfRedactor(document).RedactAsync(0, new[] { area }, 72));

            var types = await document.Thread.InvokeAsync(() =>
            {
                var page = document.GetPage(0);
                return Enumerable.Range(0, PdfiumNative.FPDFPage_CountObjects(page))
                    .Select(i => PdfiumNative.FPDFPageObj_GetType(PdfiumNative.FPDFPage_GetObject(page, i)))
                    .ToArray();
            });

            // Left: the square outside the mark and the black box drawn over the mark.
            Assert.Equal(new[] { PdfiumNative.PageObjPath, PdfiumNative.PageObjPath }, types);
        }

        [Fact]
        public async Task Form_UnderAMark_TurnsThePageIntoAnImage()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("q 1 0 0 1 100 500 cm /Fm1 Do Q BT /F1 12 Tf 72 700 Td (Elsewhere) Tj ET"));
            var before = await new PdfTextReader(document).GetPageTextAsync(0);

            var method = await new PdfRedactor(document).RedactAsync(0, Marks(before, "Inside"), 72);

            Assert.Equal(RedactionMethod.PageImage, method);
            Assert.DoesNotContain("Inside", (await new PdfTextReader(document).GetPageTextAsync(0)).Text);
        }

        [Fact]
        public async Task CommentsOverAMark_AreDeleted()
        {
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage("BT /F1 24 Tf 72 700 Td (Alpha Secret Omega) Tj ET"));
            var before = await new PdfTextReader(document).GetPageTextAsync(0);
            var mark = Marks(before, "Secret")[0];
            var comments = new PdfAnnotationEditor(document, new FixedClock());
            await comments.AddShapeAsync(0, ShapeKind.Rectangle, mark.Inflate(1), MarkupColor.Red, 1, "Jay");
            await comments.AddShapeAsync(0, ShapeKind.Rectangle, new PdfRect(100, 100, 200, 200), MarkupColor.Red, 1, "Jay");

            await new PdfRedactor(document).RedactAsync(0, new[] { mark }, 72);

            var left = Assert.Single(await comments.GetAnnotationsAsync());
            Assert.Equal(100, left.Rect.Left, 0);
        }

        private static PdfRect[] Marks(PageText text, string word) =>
            TextSearcher.Find(text, word, new SearchOptions(MatchCase: true)).SelectMany(hit => hit.Rects).ToArray();

        /// <summary>Each character of <paramref name="word"/> sits where it did before, within half a point.</summary>
        private static void AssertSamePlace(PageText before, PageText after, string word)
        {
            var a = before.Text.IndexOf(word, StringComparison.Ordinal);
            var b = after.Text.IndexOf(word, StringComparison.Ordinal);
            Assert.True(a >= 0 && b >= 0, $"'{word}' is missing: [{before.Text}] -> [{after.Text}]");
            for (var i = 0; i < word.Length; i++)
            {
                Assert.Equal(before.Chars[a + i].Box.Left, after.Chars[b + i].Box.Left, 0.5);
                Assert.Equal(before.Chars[a + i].Box.Bottom, after.Chars[b + i].Box.Bottom, 0.5);
            }
        }

        private static async Task<bool> DarkAtAsync(PdfiumDocument document, PdfRect area)
        {
            var info = (await document.GetPagesAsync())[0];
            var page = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 612, 792), new RenderOptions());
            var view = PageTransform.ToView(info, area, 1.0);
            var at = ((int)(view.Y + (view.Height / 2)) * page.Stride) + ((int)(view.X + (view.Width / 2)) * 4);
            return page.Pixels[at] < 30;
        }
    }
}
