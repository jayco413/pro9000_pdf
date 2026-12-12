using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class TextGeometryTests
    {
        [Fact]
        public void LineRects_GivesOneRectPerLine()
        {
            var text = TextFixtures.Lines("Hello", "World");

            var rects = TextGeometry.LineRects(text, 2, text.Chars.Count);

            Assert.Equal(2, rects.Count);
            Assert.Equal(new PdfRect(20, 688, 50, 700), rects[0]);
            Assert.Equal(new PdfRect(0, 668, 50, 680), rects[1]);
        }

        [Fact]
        public void LineRects_GroupsVerticalTextOnRotatedPages()
        {
            // Characters stacked upwards, as text written for a page rotated 90 degrees appears in page space.
            var chars = Enumerable.Range(0, 4).Select(i => new TextChar('A', new PdfRect(500, 300 + (i * 8), 512, 308 + (i * 8)))).ToArray();

            var rects = TextGeometry.LineRects(new PageText(0, chars), 0, 4);

            Assert.Equal(new PdfRect(500, 300, 512, 332), Assert.Single(rects));
        }

        [Fact]
        public void LineRects_DoesNotJoinTheFirstCharacterOfTheNextLine()
        {
            // "AB" then "C" directly below "A": C overlaps the first line's width but not its last character.
            var chars = new[]
            {
                new TextChar('A', new PdfRect(0, 100, 10, 112)),
                new TextChar('B', new PdfRect(10, 100, 20, 112)),
                new TextChar('C', new PdfRect(0, 86, 10, 98)),
            };

            Assert.Equal(2, TextGeometry.LineRects(new PageText(0, chars), 0, 3).Count);
        }

        [Fact]
        public void NearestChar_PrefersTheLineUnderThePoint()
        {
            var text = TextFixtures.Lines("Hello", "World");

            // Far to the right of the second line.
            var index = TextGeometry.NearestChar(text, new PdfPoint(500, 674));

            Assert.Equal('d', text.Text[index]);
        }

        [Fact]
        public void SelectionBetween_IncludesCharactersPastTheirMiddle()
        {
            var text = TextFixtures.Lines("Hello world");

            var range = TextGeometry.SelectionBetween(text, new PdfPoint(1, 694), new PdfPoint(48, 694));

            Assert.Equal("Hello", TextGeometry.Extract(text, range));
        }

        [Fact]
        public void SelectionBetween_WorksBackwards()
        {
            var text = TextFixtures.Lines("Hello world");

            var range = TextGeometry.SelectionBetween(text, new PdfPoint(48, 694), new PdfPoint(1, 694));

            Assert.Equal("Hello", TextGeometry.Extract(text, range));
        }

        [Fact]
        public void SelectionBetween_EmptyPageSelectsNothing()
        {
            Assert.True(TextGeometry.SelectionBetween(PageText.Empty(0), new PdfPoint(0, 0), new PdfPoint(10, 10)).IsEmpty);
        }

        [Fact]
        public void WordAt_ExpandsToTheWholeWord()
        {
            var text = TextFixtures.Lines("Hello brave world");

            Assert.Equal("brave", TextGeometry.Extract(text, TextGeometry.WordAt(text, 8)));
            Assert.Equal(" ", TextGeometry.Extract(text, TextGeometry.WordAt(text, 5)));
        }

        [Fact]
        public void Extract_UsesPlatformNewlines()
        {
            var text = TextFixtures.Lines("One", "Two");

            Assert.Equal("One" + Environment.NewLine + "Two", TextGeometry.Extract(text, new TextRange(0, 0, text.Chars.Count)));
        }
    }
}
