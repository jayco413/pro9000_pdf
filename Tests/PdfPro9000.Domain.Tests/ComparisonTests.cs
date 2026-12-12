using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class ComparisonTests
    {
        [Theory]
        [InlineData("abcdef", "abcdef")]
        [InlineData("", "abc")]
        [InlineData("abc", "")]
        [InlineData("abcabba", "cbabac")]
        [InlineData("the quick fox", "the slow brown fox")]
        public void Diff_RebuildsBothSequences(string a, string b)
        {
            var ops = SequenceDiff.Diff(a.ToCharArray(), b.ToCharArray(), EqualityComparer<char>.Default, 100)!;

            var rebuiltA = string.Concat(ops.Where(op => op.Kind != DiffKind.Insert).Select(op => a[op.AStart..op.AEnd]));
            var rebuiltB = string.Concat(ops.Where(op => op.Kind != DiffKind.Delete).Select(op => b[op.BStart..op.BEnd]));
            Assert.Equal(a, rebuiltA);
            Assert.Equal(b, rebuiltB);
            Assert.All(ops.Where(op => op.Kind == DiffKind.Equal), op => Assert.Equal(a[op.AStart..op.AEnd], b[op.BStart..op.BEnd]));
        }

        [Fact]
        public void Diff_IsShortest()
        {
            var ops = SequenceDiff.Diff("abcabba".ToCharArray(), "cbabac".ToCharArray(), EqualityComparer<char>.Default, 100)!;

            // The classic example needs five edits.
            Assert.Equal(5, ops.Where(op => op.Kind != DiffKind.Equal).Sum(op => (op.AEnd - op.AStart) + (op.BEnd - op.BStart)));
        }

        [Fact]
        public void Diff_GivesUpPastTheLimit()
        {
            Assert.Null(SequenceDiff.Diff("abcdefgh".ToCharArray(), "stuvwxyz".ToCharArray(), EqualityComparer<char>.Default, 5));
        }

        [Fact]
        public void CompareText_DescribesAddedDeletedAndChangedWords()
        {
            var older = new[] { Page(0, "The quick brown fox jumps over the lazy dog") };
            var newer = new[] { Page(0, "The quick red fox jumps over the dog today") };

            var changes = DocumentComparer.CompareText(older, newer);

            Assert.Collection(
                changes,
                c => Assert.Equal((ChangeKind.Changed, "brown", "red"), (c.Kind, c.OldText, c.NewText)),
                c => Assert.Equal((ChangeKind.Deleted, "lazy", string.Empty), (c.Kind, c.OldText, c.NewText)),
                c => Assert.Equal((ChangeKind.Added, string.Empty, "today"), (c.Kind, c.OldText, c.NewText)));

            // "red" is characters 10-12 of the newer page, 6 points each.
            var area = Assert.Single(changes[0].NewAreas);
            Assert.Equal(60, area.Rect.Left);
            Assert.Equal(78, area.Rect.Right);
        }

        [Fact]
        public void CompareText_FollowsTextAcrossPages()
        {
            var older = new[] { Page(0, "one two three"), Page(1, "four five six") };
            var newer = new[] { Page(0, "zero one two"), Page(1, "three four five six") };

            var changes = DocumentComparer.CompareText(older, newer);

            var added = Assert.Single(changes);
            Assert.Equal(ChangeKind.Added, added.Kind);
            Assert.Equal("zero", added.NewText);
            Assert.Equal(0, added.NewAreas.Single().PageIndex);
        }

        [Fact]
        public void CompareText_SameText_HasNoChanges()
        {
            Assert.Empty(DocumentComparer.CompareText(new[] { Page(0, "a b c") }, new[] { Page(0, "a  b\nc") }));
        }

        [Fact]
        public void MatchPages_FollowsInsertedPages()
        {
            var older = new[] { Page(0, "alpha beta gamma"), Page(1, "delta epsilon zeta") };
            var newer = new[] { Page(0, "alpha beta gamma"), Page(1, "a brand new page"), Page(2, "delta epsilon zeta") };

            Assert.Equal(new[] { 0, -1, 1 }, DocumentComparer.MatchPages(older, newer));
        }

        [Fact]
        public void PixelDiff_JoinsNearbyChangesAndIgnoresFaintOnes()
        {
            const int Width = 60, Height = 40, Stride = Width * 4;
            var a = new byte[Stride * Height];
            Array.Fill(a, (byte)255);
            var b = (byte[])a.Clone();
            Paint(b, Stride, 10, 10, 4, 4, 0);
            Paint(b, Stride, 16, 10, 4, 4, 0);
            Paint(b, Stride, 50, 30, 4, 4, 0);
            Paint(b, Stride, 30, 30, 4, 4, 240);

            var areas = PixelDiff.ChangedAreas(a, b, Width, Height, Stride);

            Assert.Equal(2, areas.Count);
            Assert.Contains(areas, r => r.X <= 10 && r.Right >= 20 && r.Y <= 10 && r.Bottom >= 14);
            Assert.Contains(areas, r => r.X <= 50 && r.Right >= 54);
        }

        private static void Paint(byte[] pixels, int stride, int x0, int y0, int width, int height, byte value)
        {
            for (var y = y0; y < y0 + height; y++)
            {
                for (var x = x0; x < x0 + width; x++)
                {
                    pixels[(y * stride) + (x * 4)] = pixels[(y * stride) + (x * 4) + 1] = pixels[(y * stride) + (x * 4) + 2] = value;
                }
            }
        }

        /// <summary>One line of text with a 6-point box per character.</summary>
        private static PageText Page(int index, string value) =>
            new(index, value.Select((c, i) => new TextChar(c, new PdfRect(i * 6, 700, (i * 6) + 6, 712))).ToArray());
    }
}
