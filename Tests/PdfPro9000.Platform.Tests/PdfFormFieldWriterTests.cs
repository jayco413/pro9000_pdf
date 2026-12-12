using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Structure;

namespace PdfPro9000.Platform.Tests
{
    public class PdfFormFieldWriterTests
    {
        [Fact]
        public async Task AddsEveryKindOfField_AndListsThemBack()
        {
            var bytes = await TestDocuments.WithPagesAsync("Page one");
            var fields = new[]
            {
                new FormFieldSpec(FormFieldKind.Text, "First name:", 0, new PdfRect(100, 700, 300, 718)) { Tooltip = "Your given name", Required = true },
                new FormFieldSpec(FormFieldKind.MultilineText, "Comments", 0, new PdfRect(100, 600, 400, 680)),
                new FormFieldSpec(FormFieldKind.CheckBox, "Agree", 0, new PdfRect(100, 560, 112, 572)),
                new FormFieldSpec(FormFieldKind.RadioButton, "Size", 0, new PdfRect(100, 520, 112, 532)) { RadioValue = "Small" },
                new FormFieldSpec(FormFieldKind.RadioButton, "Size", 0, new PdfRect(140, 520, 152, 532)) { RadioValue = "Large" },
                new FormFieldSpec(FormFieldKind.Dropdown, "Color", 0, new PdfRect(100, 480, 200, 496)) { Options = new[] { "Red", "Green" } },
                new FormFieldSpec(FormFieldKind.ListBox, "Fruit", 0, new PdfRect(100, 400, 200, 460)) { Options = new[] { "Apple", "Pear" } },
            };

            var added = await PdfFormFieldWriter.AddAsync(bytes, null, fields);

            // The app saves through PDFium between edits, so list what PDFium writes back.
            await using var document = await PdfiumDocument.OpenAsync(added);
            Assert.True(document.HasForm);
            var listed = await PdfFormFieldWriter.ListAsync(await document.SaveAsync(), null);
            Assert.Equal(
                new[]
                {
                    ("First name", FormFieldKind.Text), ("Comments", FormFieldKind.MultilineText), ("Agree", FormFieldKind.CheckBox),
                    ("Size", FormFieldKind.RadioButton), ("Size", FormFieldKind.RadioButton), ("Color", FormFieldKind.Dropdown), ("Fruit", FormFieldKind.ListBox),
                },
                listed.Select(f => (f.Name, f.Kind)));
            Assert.Equal(("Your given name", true), (listed[0].Tooltip, listed[0].Required));
            Assert.Equal(new[] { "Small", "Large" }, listed.Where(f => f.Kind == FormFieldKind.RadioButton).Select(f => f.RadioValue));
            Assert.Equal(new[] { "Red", "Green" }, listed[5].Options);
            Assert.Equal(new PdfRect(100, 700, 300, 718), listed[0].Rect);
        }

        [Fact]
        public async Task BorderedFields_AreDrawn_AndFieldsOnALineAreNot()
        {
            var bytes = await TestDocuments.WithPagesAsync(string.Empty);
            var added = await PdfFormFieldWriter.AddAsync(bytes, null, new[]
            {
                new FormFieldSpec(FormFieldKind.Text, "Boxed", 0, new PdfRect(100, 700, 300, 720)),
                new FormFieldSpec(FormFieldKind.Text, "On a line", 0, new PdfRect(100, 600, 300, 620)) { Border = false },
            });

            await using var document = await PdfiumDocument.OpenAsync(added);
            var page = await document.RenderAsync(0, 1.0, new PixelRegion(0, 0, 612, 792), new RenderOptions());

            Assert.True(Dark(page, 98, 72, 302, 74) > 100, "The boxed field's top edge should be drawn.");
            Assert.Equal(0, Dark(page, 98, 170, 302, 194));
        }

        [Fact]
        public async Task NewFields_CanBeFilledIn()
        {
            var added = await PdfFormFieldWriter.AddAsync(await TestDocuments.WithPagesAsync(string.Empty), null, new[]
            {
                new FormFieldSpec(FormFieldKind.Text, "City", 0, new PdfRect(100, 700, 300, 720)),
                new FormFieldSpec(FormFieldKind.CheckBox, "Agree", 0, new PdfRect(100, 600, 114, 614)),
            });
            await using var document = await PdfiumDocument.OpenAsync(added);

            await Click(document, new PdfPoint(150, 710));
            await document.FormTextAsync(0, "Boston", FormKeyModifiers.None);
            await Click(document, new PdfPoint(107, 607));
            var saved = await document.SaveAsync();

            var text = System.Text.Encoding.Latin1.GetString(saved);
            Assert.True(text.Contains("(Boston)", StringComparison.Ordinal) || text.Contains("FEFF0042006F00730074006F006E", StringComparison.OrdinalIgnoreCase), "The typed value should be saved.");
            Assert.Matches(@"/V\s*/Yes", text);
        }

        [Fact]
        public async Task TakenNames_GetANumber()
        {
            var added = await PdfFormFieldWriter.AddAsync(TestDocuments.SimpleForm(), null, new[]
            {
                new FormFieldSpec(FormFieldKind.Text, "Name", 0, new PdfRect(100, 500, 300, 520)),
                new FormFieldSpec(FormFieldKind.Text, "Name", 0, new PdfRect(100, 450, 300, 470)),
                new FormFieldSpec(FormFieldKind.CheckBox, " ", 0, new PdfRect(100, 400, 112, 412)),
            });

            var names = (await PdfFormFieldWriter.ListAsync(added, null)).Select(f => f.Name);

            Assert.Equal(new[] { "Name", "Name 2", "Name 3", "Check box" }, names);
        }

        [Fact]
        public async Task ChangesNameHelpFlagsAndChoices()
        {
            var bytes = await PdfFormFieldWriter.AddAsync(TestDocuments.SimpleForm(), null, new[]
            {
                new FormFieldSpec(FormFieldKind.Dropdown, "Color", 0, new PdfRect(100, 480, 200, 496)) { Options = new[] { "Red", "Green" } },
            });
            var color = (await PdfFormFieldWriter.ListAsync(bytes, null))[1];

            var changed = await PdfFormFieldWriter.ChangeAsync(bytes, null, color, new FormFieldChange("Favorite color", "Pick one", true, true, new[] { "Blue", "Red" }));

            var listed = (await PdfFormFieldWriter.ListAsync(changed, null))[1];
            Assert.Equal(("Favorite color", "Pick one", true, true), (listed.Name, listed.Tooltip, listed.Required, listed.ReadOnly));
            Assert.Equal(new[] { "Blue", "Red" }, listed.Options);
            var error = await Assert.ThrowsAsync<PdfOperationException>(() => PdfFormFieldWriter.ChangeAsync(changed, null, listed, new FormFieldChange("Name", string.Empty, false, false, listed.Options)));
            Assert.Contains("already named", error.Message, StringComparison.Ordinal);
        }

        [Fact]
        public async Task RemovesFields_AndRadioGroupsWithTheirLastButton()
        {
            var bytes = await PdfFormFieldWriter.AddAsync(TestDocuments.SimpleForm(), null, new[]
            {
                new FormFieldSpec(FormFieldKind.RadioButton, "Size", 0, new PdfRect(100, 520, 112, 532)) { RadioValue = "Small" },
                new FormFieldSpec(FormFieldKind.RadioButton, "Size", 0, new PdfRect(140, 520, 152, 532)) { RadioValue = "Large" },
            });
            var listed = await PdfFormFieldWriter.ListAsync(bytes, null);

            bytes = await PdfFormFieldWriter.RemoveAsync(bytes, null, listed[0]);
            bytes = await PdfFormFieldWriter.RemoveAsync(bytes, null, listed[1]);
            Assert.Equal(new[] { "Size" }, (await PdfFormFieldWriter.ListAsync(bytes, null)).Select(f => f.Name));
            bytes = await PdfFormFieldWriter.RemoveAsync(bytes, null, listed[2]);

            Assert.Empty(await PdfFormFieldWriter.ListAsync(bytes, null));
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            Assert.Empty(await new PdfAnnotationEditor(document, new FixedClock()).GetAnnotationsAsync());
        }

        [Fact]
        public async Task AddedRadioButton_JoinsTheGroupOfItsName()
        {
            var bytes = await PdfFormFieldWriter.AddAsync(TestDocuments.SimpleForm(), null, new[]
            {
                new FormFieldSpec(FormFieldKind.RadioButton, "Size", 0, new PdfRect(100, 520, 112, 532)) { RadioValue = "S" },
            });
            bytes = await PdfFormFieldWriter.AddAsync(bytes, null, new[]
            {
                new FormFieldSpec(FormFieldKind.RadioButton, "Size", 0, new PdfRect(140, 520, 152, 532)) { RadioValue = "S" },
            });

            var radios = (await PdfFormFieldWriter.ListAsync(bytes, null)).Where(f => f.Kind == FormFieldKind.RadioButton).ToList();
            Assert.Equal(new[] { ("Size", "S"), ("Size", "S2") }, radios.Select(r => (r.Name, r.RadioValue)));
        }

        [Fact]
        public async Task SignedDocuments_AreRefused()
        {
            using var certificate = PdfCertificateSignatureTests.SelfSigned("Form Tester");
            var signed = await new PdfCertificateSigner(new FixedClock()).SignAsync(TestDocuments.MarkedPage(0, 0, 10, 10), null, certificate, new CertificateSignatureOptions(0, null));

            await Assert.ThrowsAsync<PdfOperationException>(() => PdfFormFieldWriter.AddAsync(signed, null, new[] { new FormFieldSpec(FormFieldKind.Text, "X", 0, new PdfRect(10, 10, 50, 30)) }));
        }

        [Fact]
        public async Task ButtonsAndSignatureFields_KeepTheirNamesAndPlaces()
        {
            var bytes = TestDocuments.ButtonAndSignatureFields();

            var places = await PdfFormFieldWriter.ListPlacesAsync(bytes, null);
            var added = await PdfFormFieldWriter.AddAsync(bytes, null, new[] { new FormFieldSpec(FormFieldKind.Text, "Signature", 0, new PdfRect(100, 300, 300, 330)) });

            Assert.Equal(new[] { "Signature", "Print" }, places.Select(p => p.Name));
            Assert.Empty(await PdfFormFieldWriter.ListAsync(bytes, null));
            Assert.Equal("Signature 2", Assert.Single(await PdfFormFieldWriter.ListAsync(added, null)).Name);
        }

        [Fact]
        public async Task Detection_FindsTheFormOnARealPage_AndSkipsExistingFields()
        {
            const string content =
                "BT /F1 10 Tf 72 700 Td (Name:) Tj ET 0.5 w 110 699 m 300 699 l S " +
                "BT /F1 10 Tf 92 650 Td (Subscribe) Tj ET 72 648 12 12 re S " +
                "BT /F1 10 Tf 72 600 Td (Notes) Tj ET 72 500 300 90 re S " +
                "0 0 612 792 re W n 72 400 468 0.8 re f";
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(content));

            var found = await PdfFormDetection.DetectAsync(document, Array.Empty<FormFieldPlace>());

            Assert.Equal(new[] { ("Name", FormFieldKind.Text), ("Subscribe", FormFieldKind.CheckBox), ("Notes", FormFieldKind.MultilineText) }, found.Select(f => (f.Name, f.Kind)));
            var existing = new[] { new FormFieldPlace("Name", 0, found[0].Rect) };
            Assert.Equal(new[] { "Subscribe", "Notes" }, (await PdfFormDetection.DetectAsync(document, existing)).Select(f => f.Name));
        }

        [Fact]
        public async Task GeometryReader_ReadsLinesBarsAndBoxes_InsideFormsToo_ButNotClipsOrCurves()
        {
            const string content =
                "72 700 m 300 700 l S 72 650 200 0.8 re f 100 600 10 10 re S 0 0 612 792 re W n " +
                "q 1 0 0 1 300 300 cm 0 0 50 20 re S Q 200 200 m 250 250 300 200 350 200 c S";
            await using var document = await PdfiumDocument.OpenAsync(TestDocuments.ContentPage(content));

            var geometry = await new PdfPageGeometryReader(document).ReadAsync(0);

            Assert.Equal(new[] { 650.4, 700.0 }, geometry.HorizontalLines.Select(l => Math.Round((l.Bottom + l.Top) / 2, 1)).OrderBy(y => y));
            Assert.Equal(new[] { new PdfRect(100, 600, 110, 610), new PdfRect(300, 300, 350, 320) }, geometry.Boxes.OrderBy(b => b.Left));
        }

        /// <summary>Points at the field, then clicks: PDFium moves focus to the field under the pointer.</summary>
        private static async Task Click(PdfiumDocument document, PdfPoint point)
        {
            await document.FormMouseAsync(0, FormMouseAction.Move, point, FormKeyModifiers.None);
            await document.FormMouseAsync(0, FormMouseAction.Down, point, FormKeyModifiers.None);
            await document.FormMouseAsync(0, FormMouseAction.Up, point, FormKeyModifiers.None);
        }

        private static int Dark(RenderedPage page, int left, int top, int right, int bottom)
        {
            var count = 0;
            for (var y = top; y < bottom; y++)
            {
                for (var x = left; x < right; x++)
                {
                    var i = (y * page.Stride) + (x * 4);
                    if (page.Pixels[i] < 200 || page.Pixels[i + 1] < 200 || page.Pixels[i + 2] < 200)
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }
}
