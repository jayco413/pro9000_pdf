using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class ContentEditingTests
    {
        [Fact]
        public void WordsOnOneBaseline_JoinIntoALine_WithSpacesWhereTheGapsAre()
        {
            var objects = new[]
            {
                Word(0, 72, 700, "Hello"),
                Word(1, 72 + 30 + 3, 700, "big"),
                Word(2, 72 + 30 + 3 + 18 + 3, 700, "world"),
                Word(3, 72, 680, "Next line"),
            };

            var items = TextLineGrouper.Group(0, objects);

            Assert.Equal(new[] { "Hello big world", "Next line" }, items.Select(i => i.Text));
            Assert.Equal(new[] { 0, 1, 2 }, items[0].ObjectIndices);
            Assert.Equal(72, items[0].Bounds.Left);
        }

        [Fact]
        public void LettersPlacedOneByOne_JoinWithoutSpaces()
        {
            var objects = "Total".Select((c, i) => Word(i, 72 + (i * 6), 700, c.ToString())).ToArray();

            Assert.Equal("Total", Assert.Single(TextLineGrouper.Group(0, objects)).Text);
        }

        [Fact]
        public void FarApartColumns_DifferentSizes_AndRotatedText_StaySeparate()
        {
            var objects = new[]
            {
                Word(0, 72, 700, "Name"),
                Word(1, 300, 700, "Amount"),
                Word(2, 400, 700, "Big") with { FontSize = 20 },
                Word(3, 430, 700, "Turned") with { Upright = false },
                Word(4, 480, 700, " "),
            };

            Assert.Equal(new[] { "Name", "Amount", "Big", "Turned" }, TextLineGrouper.Group(0, objects).Select(i => i.Text));
        }

        [Theory]
        [InlineData("ABCDEF+Arial-BoldMT", false, false, false, true, "Helvetica-Bold")]
        [InlineData("TimesNewRomanPS-ItalicMT", false, false, false, false, "Times-Italic")]
        [InlineData("CourierNewPSMT", false, false, false, false, "Courier")]
        [InlineData("Unknown", true, false, false, false, "Times-Roman")]
        public void PicksTheClosestStandardFont(string name, bool serifFlag, bool fixedFlag, bool italicFlag, bool boldWeight, string expected)
        {
            var guess = StandardFonts.FromName(name);

            var chosen = StandardFonts.Closest(serifFlag || guess.Serif, fixedFlag || guess.FixedPitch, boldWeight || guess.Bold, italicFlag || guess.Italic);

            Assert.Equal(expected, chosen);
        }

        [Fact]
        public void MapsOneBoxOntoAnother()
        {
            var matrix = ContentPlacement.Map(new PdfRect(100, 100, 200, 150), new PdfRect(300, 400, 500, 500));

            Assert.Equal(new PdfPoint(300, 400), matrix.Apply(new PdfPoint(100, 100)));
            Assert.Equal(new PdfPoint(500, 500), matrix.Apply(new PdfPoint(200, 150)));
        }

        [Fact]
        public void FitsAPictureInsideABox_KeepingItsShape()
        {
            Assert.Equal(new PdfRect(100, 125, 300, 225), ContentPlacement.FitInside(new PdfRect(100, 100, 300, 250), 400, 200));
        }

        private static PageTextObject Word(int index, double left, double baseline, string text) =>
            new(index, new PdfRect(left, baseline - 2, left + (text.Length * 6), baseline + 8), text, 10, new PdfPoint(left, baseline), true);
    }
}
