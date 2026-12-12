using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class FormFieldDetectorTests
    {
        private static readonly (double, double) Letter = (612, 792);

        [Fact]
        public void UnderscoreBlank_BecomesATextFieldNamedByItsLabel()
        {
            var text = Line(72, 700, "Name: __________");

            var fields = FormFieldDetector.Detect(text, PageGeometry.Empty, Array.Empty<PdfRect>(), Letter);

            var field = Assert.Single(fields);
            Assert.Equal((FormFieldKind.Text, "Name"), (field.Kind, field.Name));
            Assert.Equal(72 + 6 * 6, field.Rect.Left, 3);
            Assert.Equal(72 + 16 * 6, field.Rect.Right, 3);
            Assert.False(field.Border);
        }

        [Fact]
        public void TwoBlanksOnALine_EachGetTheirOwnLabel()
        {
            var text = Line(72, 700, "Name: ________ Date: ______");

            var fields = FormFieldDetector.Detect(text, PageGeometry.Empty, Array.Empty<PdfRect>(), Letter);

            Assert.Equal(new[] { "Name", "Date" }, fields.Select(f => f.Name));
        }

        [Fact]
        public void LineWithALabelBeside_BecomesATextField()
        {
            var text = Line(72, 700, "Address");
            var geometry = new PageGeometry(new[] { new PdfRect(130, 699, 400, 699.5) }, Array.Empty<PdfRect>());

            var field = Assert.Single(FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter));

            Assert.Equal("Address", field.Name);
            Assert.Equal(new PdfRect(130, 700, 400, 700 + 16), field.Rect);
        }

        [Fact]
        public void LineWithACaptionUnderneath_BecomesATextField()
        {
            var text = Line(100, 640, "Signature of applicant");
            var geometry = new PageGeometry(new[] { new PdfRect(90, 652, 300, 653) }, Array.Empty<PdfRect>());

            Assert.Equal("Signature of applicant", Assert.Single(FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter)).Name);
        }

        [Fact]
        public void UnlabeledLine_IsADivider()
        {
            var geometry = new PageGeometry(new[] { new PdfRect(72, 400, 540, 401) }, Array.Empty<PdfRect>());

            Assert.Empty(FormFieldDetector.Detect(Line(72, 700, "Heading"), geometry, Array.Empty<PdfRect>(), Letter));
        }

        [Fact]
        public void TableRules_AreNotFields()
        {
            // An empty cell beside a filled one, with the cell's rules meeting the table's vertical lines.
            var text = Line(76, 704, "Item");
            var geometry = new PageGeometry(new[] { new PdfRect(72, 699.75, 200, 700.25), new PdfRect(200, 699.75, 340, 700.25) }, Array.Empty<PdfRect>())
            {
                VerticalLines = new[] { new PdfRect(71.75, 680, 72.25, 720), new PdfRect(199.75, 680, 200.25, 720), new PdfRect(339.75, 680, 340.25, 720) },
            };

            Assert.Empty(FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter));
        }

        [Fact]
        public void LabelFarAcrossThePage_DoesNotNameALine()
        {
            var text = Line(72, 700, "Total");
            var geometry = new PageGeometry(new[] { new PdfRect(400, 699, 540, 699.5) }, Array.Empty<PdfRect>());

            Assert.Empty(FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter));
        }

        [Fact]
        public void TextUnderALineWithTextAboveIt_IsTheNextRowNotACaption()
        {
            var text = Combine(Line(100, 703, "Row one"), Line(100, 688, "Row two"));
            var geometry = new PageGeometry(new[] { new PdfRect(90, 700, 300, 700.5) }, Array.Empty<PdfRect>());

            Assert.Empty(FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter));
        }

        [Fact]
        public void FooterRuleOverRunningText_IsNotAField()
        {
            var text = Line(72, 40, "Company confidential page 3");
            var geometry = new PageGeometry(new[] { new PdfRect(36, 55, 576, 55.5) }, Array.Empty<PdfRect>());

            Assert.Empty(FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter));
        }

        [Fact]
        public void FieldsOnStackedLines_StopBelowTheLineAbove()
        {
            var text = Combine(Line(72, 700, "Line 1"), Line(72, 690, "Line 2"));
            var geometry = new PageGeometry(new[] { new PdfRect(120, 699.75, 200, 700.25), new PdfRect(120, 689.75, 200, 690.25) }, Array.Empty<PdfRect>());

            var fields = FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter);

            Assert.Equal(2, fields.Count);
            Assert.Equal(699.25, fields[1].Rect.Top, 3);
        }

        [Fact]
        public void UnderlinedText_IsNotAField()
        {
            var text = Line(72, 700, "Important notice");
            var geometry = new PageGeometry(new[] { new PdfRect(72, 698, 168, 698.5) }, Array.Empty<PdfRect>());

            Assert.Empty(FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter));
        }

        [Fact]
        public void SmallSquare_IsACheckBoxNamedByTheTextAfterIt()
        {
            var text = Line(90, 600, "I agree to the terms");
            var geometry = new PageGeometry(Array.Empty<PdfRect>(), new[] { new PdfRect(72, 599, 82, 609) });

            var field = Assert.Single(FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter));

            Assert.Equal((FormFieldKind.CheckBox, "I agree to the terms"), (field.Kind, field.Name));
            Assert.Equal(new PdfRect(72, 599, 82, 609), field.Rect);
        }

        [Fact]
        public void CheckBoxCharacter_IsACheckBox()
        {
            var field = Assert.Single(FormFieldDetector.Detect(Line(72, 600, "☐ Yes"), PageGeometry.Empty, Array.Empty<PdfRect>(), Letter));

            Assert.Equal((FormFieldKind.CheckBox, "Yes"), (field.Kind, field.Name));
        }

        [Fact]
        public void EmptyBoxes_BecomeTextAndMultilineFields_ButBoxesWithTextDoNot()
        {
            var text = Combine(Line(72, 700, "City"), Line(72, 660, "Comments"), Line(300, 500, "Printed text"));
            var geometry = new PageGeometry(Array.Empty<PdfRect>(), new[]
            {
                new PdfRect(110, 696, 300, 714),
                new PdfRect(72, 560, 540, 655),
                new PdfRect(290, 490, 400, 515),
            });

            var fields = FormFieldDetector.Detect(text, geometry, Array.Empty<PdfRect>(), Letter);

            Assert.Equal(new[] { (FormFieldKind.Text, "City"), (FormFieldKind.MultilineText, "Comments") }, fields.Select(f => (f.Kind, f.Name)));
            Assert.Equal(new PdfRect(111, 697, 299, 713), fields[0].Rect);
        }

        [Fact]
        public void ExistingFields_AreLeftAlone()
        {
            var text = Line(72, 700, "Name: __________");

            Assert.Empty(FormFieldDetector.Detect(text, PageGeometry.Empty, new[] { new PdfRect(100, 698, 170, 716) }, Letter));
        }

        [Fact]
        public void FieldsComeInReadingOrder_WithUniqueNames()
        {
            var text = Combine(Line(300, 700, "Phone ______"), Line(72, 700, "Phone ______"), Line(72, 650, "Email ______"));

            var fields = FormFieldDetector.Detect(text, PageGeometry.Empty, Array.Empty<PdfRect>(), Letter);

            Assert.Equal(new[] { "Phone", "Phone 2", "Email" }, fields.Select(f => f.Name));
            Assert.True(fields[0].Rect.Left < fields[1].Rect.Left);
        }

        [Fact]
        public void BlankRightUnderAnotherLine_LeavesRoomForTheTextAbove()
        {
            var text = Combine(Line(72, 708, "Instructions here"), Line(72, 700, "Name ________"));

            var field = Assert.Single(FormFieldDetector.Detect(text, PageGeometry.Empty, Array.Empty<PdfRect>(), Letter));

            Assert.True(field.Rect.Top <= 708);
        }

        [Theory]
        [InlineData("First name:", "First name")]
        [InlineData("  Date of birth (mm/dd/yyyy) ", "Date of birth (mm/dd/yyyy)")]
        [InlineData("No. of items", "No of items")]
        [InlineData("* Required ___", "Required")]
        public void NamesComeFromLabels(string label, string expected)
        {
            Assert.Equal(expected, FormFieldNamer.FromLabel(label));
        }

        [Fact]
        public void LongLabels_AreShortenedAtAWord()
        {
            var name = FormFieldNamer.FromLabel("Please describe in your own words the reason for this request");

            Assert.True(name.Length <= FormFieldNamer.MaxLength);
            Assert.EndsWith("the", name, StringComparison.Ordinal);
        }

        /// <summary>One line of 6-point-wide, 10-point-tall characters starting at (x, baseline).</summary>
        private static PageText Line(double x, double baseline, string value) =>
            new(0, value.Select((c, i) => new TextChar(c, c == ' ' ? default : new PdfRect(x + i * 6, c == '_' ? baseline - 1.5 : baseline, x + i * 6 + 6, c == '_' ? baseline - 0.5 : baseline + 10))).ToArray());

        private static PageText Combine(params PageText[] lines) =>
            new(0, lines.SelectMany(l => l.Chars.Append(new TextChar('\n', default))).ToArray());
    }
}
