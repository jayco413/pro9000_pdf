using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class TextSearcherTests
    {
        [Fact]
        public void Find_IsCaseInsensitiveByDefault()
        {
            var text = TextFixtures.Lines("Apple apple APPLE");

            Assert.Equal(3, TextSearcher.Find(text, "apple", new SearchOptions()).Count);
        }

        [Fact]
        public void Find_MatchCase()
        {
            var text = TextFixtures.Lines("Apple apple APPLE");

            var hit = Assert.Single(TextSearcher.Find(text, "apple", new SearchOptions(MatchCase: true)));
            Assert.Equal(new TextRange(0, 6, 11), hit.Range);
        }

        [Fact]
        public void Find_WholeWords()
        {
            var text = TextFixtures.Lines("cat concatenate cat");

            var hits = TextSearcher.Find(text, "cat", new SearchOptions(WholeWords: true));

            Assert.Equal(new[] { 0, 16 }, hits.Select(h => h.Range.Start));
        }

        [Fact]
        public void Find_MatchesAcrossLineBreaks()
        {
            var text = TextFixtures.Lines("annual", "report");

            var hit = Assert.Single(TextSearcher.Find(text, "annual report", new SearchOptions()));

            Assert.Equal(2, hit.Rects.Count);
        }

        [Fact]
        public void Find_IgnoresBlankQueries()
        {
            Assert.Empty(TextSearcher.Find(TextFixtures.Lines("text"), "   ", new SearchOptions()));
        }
    }
}
