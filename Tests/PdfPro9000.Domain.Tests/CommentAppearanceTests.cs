using System.Globalization;
using System.Text.RegularExpressions;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class CommentAppearanceTests
    {
        [Fact]
        public void Metrics_KnownWidths()
        {
            Assert.Equal(278, HelveticaMetrics.Width(' '));
            Assert.Equal(667, HelveticaMetrics.Width('A'));
            Assert.Equal(556, HelveticaMetrics.Width('é'));
            Assert.Equal(1000, HelveticaMetrics.Width('—'));
            Assert.Equal(6.67 + 5.56, HelveticaMetrics.Measure("Ab", 10), 3);
        }

        [Fact]
        public void Wrap_BreaksBetweenWords()
        {
            var lines = TextWrapper.Wrap("one two three four", 9, text => text.Length);

            Assert.Equal(new[] { "one two", "three", "four" }, lines);
        }

        [Fact]
        public void Wrap_KeepsLineBreaksAndBlankLines()
        {
            Assert.Equal(new[] { "a", string.Empty, "b c" }, TextWrapper.Wrap("a\r\n\nb c", 10, text => text.Length));
        }

        [Fact]
        public void Wrap_SplitsWordsTooLongForALine()
        {
            Assert.Equal(new[] { "abcd", "efgh", "ij" }, TextWrapper.Wrap("abcdefghij", 4, text => text.Length));
        }

        [Theory]
        [InlineData("plain", "(plain)")]
        [InlineData("a(b)c\\", "(a\\(b\\)c\\\\)")]
        [InlineData("café", "(caf\\351)")]
        [InlineData("€", "(\\200)")]
        [InlineData("日", "(?)")]
        public void PdfString_EncodesWinAnsi(string text, string expected)
        {
            Assert.Equal(expected, CommentAppearance.PdfString(text));
        }

        [Fact]
        public void TextBox_WritesEachLineWithBorder()
        {
            var style = new TextBoxStyle(10, MarkupColor.Black, MarkupColor.Red, MarkupColor.Yellow, 1);
            var appearance = CommentAppearance.TextBox(new PdfRect(100, 100, 300, 200), 0, "Hello\nWorld", style);

            Assert.Equal(new PdfRect(100, 100, 300, 200), appearance.BoundingBox);
            Assert.True(appearance.UsesFont);
            Assert.Contains("(Hello) Tj", appearance.Content);
            Assert.Contains("(World) Tj", appearance.Content);
            Assert.Contains(" re S", appearance.Content);
            Assert.Contains(" re f", appearance.Content);

            // Upright page: the text matrix runs along +x, the first baseline near the top of the box.
            var matrix = TextMatrices(appearance.Content)[0];
            Assert.Equal(new[] { 1.0, 0, 0, 1 }, matrix[..4]);
            Assert.True(matrix[5] > 180 && matrix[5] < 200);
        }

        [Fact]
        public void TextBox_OnRotatedPage_RunsAlongTheDisplay()
        {
            // A page turned a quarter clockwise shows page +y as screen right.
            var appearance = CommentAppearance.TextBox(new PdfRect(100, 100, 200, 300), 1, "Hi", TextBoxStyle.Default);

            var matrix = TextMatrices(appearance.Content)[0];
            Assert.Equal(new[] { 0.0, 1, -1, 0 }, matrix[..4]);
        }

        [Fact]
        public void TextBox_WithoutBorderOrFill_DrawsOnlyText()
        {
            var style = new TextBoxStyle(12, MarkupColor.Blue, null, null);
            var appearance = CommentAppearance.TextBox(new PdfRect(0, 0, 100, 50), 0, "x", style);

            Assert.DoesNotContain(" re S", appearance.Content);
            Assert.DoesNotContain(" re f", appearance.Content);
            Assert.Equal("/Helv 12 Tf 0.118 0.533 0.898 rg", CommentAppearance.DefaultAppearance(style));
        }

        [Fact]
        public void Callout_CoversTargetAndReturnsLine()
        {
            var box = new PdfRect(200, 200, 300, 250);
            var (appearance, line) = CommentAppearance.Callout(box, new PdfPoint(100, 100), 0, "Note", TextBoxStyle.Default);

            Assert.Equal(new PdfPoint(100, 100), line[0]);
            Assert.Equal(new PdfPoint(200, 200), line[1]);
            Assert.True(appearance.BoundingBox.Left < 100 && appearance.BoundingBox.Bottom < 100);
            Assert.Equal(300, appearance.BoundingBox.Right);
            Assert.Contains("200 200 m 100 100 l S", appearance.Content);
        }

        [Fact]
        public void Callout_TargetInsideBox_HasNoLine()
        {
            var box = new PdfRect(0, 0, 100, 100);
            var (appearance, _) = CommentAppearance.Callout(box, new PdfPoint(50, 50), 0, "x", TextBoxStyle.Default);

            Assert.Equal(box, appearance.BoundingBox);
        }

        [Fact]
        public void Cloud_ScallopsAroundTheBox()
        {
            var inner = new PdfRect(100, 100, 200, 160);
            var appearance = CommentAppearance.Cloud(inner, MarkupColor.Red, 1);

            Assert.Equal(inner.Inflate(CommentAppearance.CloudMargin(1)), appearance.BoundingBox);
            Assert.False(appearance.UsesFont);
            var curves = Regex.Matches(appearance.Content, " c\n").Count;
            Assert.True(curves >= 16, $"Expected scallops on every side, got {curves}.");
            Assert.EndsWith("h S Q\n", appearance.Content);
        }

        [Fact]
        public void Stamp_ShowsLabelAndDetail()
        {
            var (width, height) = CommentAppearance.StampSize(StampKind.Confidential);
            var appearance = CommentAppearance.Stamp(new PdfRect(0, 0, width, height), 0, StampKind.Confidential, "Jay, 2026-12-11");

            Assert.Contains("(CONFIDENTIAL) Tj", appearance.Content);
            Assert.Contains("(Jay, 2026-12-11) Tj", appearance.Content);
            Assert.Contains("/HeBo", appearance.Content);
            Assert.Equal("Confidential", CommentAppearance.StampName(StampKind.Confidential));
            Assert.True(width >= 120);
        }

        [Fact]
        public void NearestEdgePoint_Clamps()
        {
            var box = new PdfRect(0, 0, 10, 10);

            Assert.Equal(new PdfPoint(10, 5), CommentAppearance.NearestEdgePoint(box, new PdfPoint(20, 5)));
            Assert.Equal(new PdfPoint(0, 0), CommentAppearance.NearestEdgePoint(box, new PdfPoint(-5, -5)));
        }

        [Fact]
        public void WinAnsiCodes()
        {
            Assert.True(WinAnsiText.TryGetCode('€', out var euro));
            Assert.Equal(0x80, euro);
            Assert.True(WinAnsiText.TryGetCode('Ÿ', out var y));
            Assert.Equal(0x9F, y);
            Assert.False(WinAnsiText.TryGetCode('日', out _));
        }

        private static double[][] TextMatrices(string content) =>
            Regex.Matches(content, @"([-\d.]+) ([-\d.]+) ([-\d.]+) ([-\d.]+) ([-\d.]+) ([-\d.]+) Tm")
                .Select(m => Enumerable.Range(1, 6).Select(i => double.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture)).ToArray())
                .ToArray();
    }
}
