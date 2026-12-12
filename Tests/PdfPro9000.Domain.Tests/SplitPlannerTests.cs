using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class SplitPlannerTests
    {
        [Fact]
        public void EveryNPages_LastGroupMayBeShorter()
        {
            var groups = SplitPlanner.EveryNPages(7, 3);

            Assert.Equal(new[] { new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6 } }, groups.Select(g => g.ToArray()));
        }

        [Fact]
        public void EveryNPages_HandlesEmptyAndBadSizes()
        {
            Assert.Empty(SplitPlanner.EveryNPages(0, 3));
            Assert.Equal(3, SplitPlanner.EveryNPages(3, 0).Count);
        }

        [Fact]
        public void ByRanges_KeepsTypedOrder()
        {
            Assert.True(SplitPlanner.TryByRanges("4-5, 1-2", 5, out var groups, out _));
            Assert.Equal(new[] { new[] { 3, 4 }, new[] { 0, 1 } }, groups.Select(g => g.ToArray()));
        }

        [Fact]
        public void ByRanges_ReportsErrors()
        {
            Assert.False(SplitPlanner.TryByRanges("1-2, 9", 5, out _, out var error));
            Assert.Contains("between 1 and 5", error);
            Assert.False(SplitPlanner.TryByRanges(" ", 5, out _, out _));
        }

        [Fact]
        public void OutputNames()
        {
            var source = Path.Combine(Path.GetTempPath(), "x", "Report.pdf");
            Assert.Equal("Report (pages 1-3).pdf", OutputFileNamer.ForPages(source, new[] { 0, 1, 2 }));
            Assert.Equal("Report (page 4).pdf", OutputFileNamer.ForPages(source, new[] { 3 }));
            Assert.Equal("Report - Page 007.png", OutputFileNamer.ForPageImage("Report.pdf", 6, 120, ".png"));
        }

        [Fact]
        public void Unique_AddsANumberUntilFree()
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\x\a.pdf", @"C:\x\a (2).pdf" };

            Assert.Equal(@"C:\x\a (3).pdf", OutputFileNamer.Unique(@"C:\x\a.pdf", taken.Contains));
            Assert.Equal(@"C:\x\b.pdf", OutputFileNamer.Unique(@"C:\x\b.pdf", taken.Contains));
        }
    }
}
