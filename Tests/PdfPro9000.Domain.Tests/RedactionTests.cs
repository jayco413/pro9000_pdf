using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class RedactionTests
    {
        private static readonly PdfRect[] Area = { new(100, 100, 200, 120) };

        [Theory]
        [InlineData(110, 102, 116, 114, true)] // inside
        [InlineData(196, 102, 204, 114, true)] // middle at the edge, half covered
        [InlineData(198, 102, 210, 114, false)] // a sliver covered
        [InlineData(210, 102, 216, 114, false)] // outside
        [InlineData(150, 116, 156, 128, true)] // top third covered, more than a quarter
        public void RemovesChar(double left, double bottom, double right, double top, bool expected)
        {
            Assert.Equal(expected, RedactionGeometry.RemovesChar(new PdfRect(left, bottom, right, top), Area));
        }

        [Fact]
        public void Covers_NeedsOneMarkOverTheWhole()
        {
            Assert.True(RedactionGeometry.Covers(new PdfRect(110, 105, 190, 115), Area));
            Assert.False(RedactionGeometry.Covers(new PdfRect(90, 105, 190, 115), Area));
            Assert.True(RedactionGeometry.Touches(new PdfRect(90, 105, 190, 115), Area));
        }

        [Fact]
        public void KeptWords_SplitAtSpacesAndRemovedText()
        {
            var chars = "ab cdef gh".ToCharArray();
            var removed = new[] { false, false, false, false, true, true, false, false, false, false };

            var words = RedactionGeometry.KeptWords(chars, removed);

            Assert.Equal(new[] { (0, 2), (3, 4), (6, 7), (8, 10) }, words);
        }

        [Fact]
        public void Finder_FindsTermsAndPatterns()
        {
            var text = Text("Call Ann at (555) 123-4567 or ann@example.com. SSN 123-45-6789. Card 4111 1111 1111 1111. Ref 4111 1111 1111 1112.");

            var hits = RedactionFinder.Find(text, new[] { "Ann" }, RedactionPattern.PhoneNumbers | RedactionPattern.EmailAddresses | RedactionPattern.SocialSecurityNumbers | RedactionPattern.CardNumbers, new SearchOptions(WholeWords: true));

            var found = hits.Select(hit => text.Text[hit.Range.Start..hit.Range.End]).ToArray();
            Assert.Equal(new[] { "Ann", "(555) 123-4567", "ann@example.com", "123-45-6789", "4111 1111 1111 1111" }, found);
        }

        [Fact]
        public void Finder_MergesOverlappingHits()
        {
            var text = Text("write to ann@example.com today");

            var hits = RedactionFinder.Find(text, new[] { "example" }, RedactionPattern.EmailAddresses, new SearchOptions());

            Assert.Equal("ann@example.com", text.Text[hits.Single().Range.Start..hits.Single().Range.End]);
        }

        [Fact]
        public void Finder_WithNothingToFind_IsEmpty()
        {
            Assert.Empty(RedactionFinder.Find(Text("nothing here"), new[] { " ", "" }, RedactionPattern.None, new SearchOptions()));
        }

        [Theory]
        [InlineData("4111 1111 1111 1111", true)]
        [InlineData("5500-0000-0000-0004", true)]
        [InlineData("4111 1111 1111 1112", false)]
        [InlineData("1234", false)]
        public void Luhn(string number, bool expected)
        {
            Assert.Equal(expected, RedactionFinder.PassesLuhn(number));
        }

        /// <summary>One line of text with a 6-point box per character.</summary>
        private static PageText Text(string value) =>
            new(0, value.Select((c, i) => new TextChar(c, new PdfRect(i * 6, 700, (i * 6) + 6, 712))).ToArray());

        [Theory]
        [InlineData(72, 649, 540, 651, 2, true)]
        [InlineData(300, 100, 301, 700, 2, true)]
        [InlineData(0, 0, 612, 792, 5, true)]
        [InlineData(100, 300, 220, 340, 5, false)]
        [InlineData(72, 690, 400, 712, 5, false)]
        [InlineData(36, 36, 576, 756, 900, false)]
        [InlineData(72, 649, 540, 651, 400, false)]
        [InlineData(0, 0, 612, 792, 0, false)]
        public void OnlySimpleRulesAndBackgrounds_MayStayUnderAMark(double left, double bottom, double right, double top, int segments, bool stays)
        {
            Assert.Equal(stays, RedactionGeometry.PathCanStay(new PdfRect(left, bottom, right, top), segments, 612, 792));
        }
    }
}
