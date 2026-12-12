using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class CommandLineParserTests
    {
        [Fact]
        public void Parse_CollectsFiles()
        {
            var request = CommandLineParser.Parse(new[] { @"C:\a.pdf", "\"C:\\b c.pdf\"" });

            Assert.Equal(new[] { @"C:\a.pdf", @"C:\b c.pdf" }, request.Files);
            Assert.Null(request.Page);
            Assert.False(request.Print);
        }

        [Theory]
        [InlineData(new[] { "--page", "3", "x.pdf" }, 3)]
        [InlineData(new[] { "--page=7", "x.pdf" }, 7)]
        [InlineData(new[] { "/A", "page=4&zoom=100", "x.pdf" }, 4)]
        [InlineData(new[] { "--page", "0", "x.pdf" }, null)]
        [InlineData(new[] { "--page", "abc", "x.pdf" }, null)]
        public void Parse_ReadsThePage(string[] args, int? page)
        {
            var request = CommandLineParser.Parse(args);

            Assert.Equal(page, request.Page);
            Assert.Equal(new[] { "x.pdf" }, request.Files);
        }

        [Fact]
        public void Parse_Print()
        {
            Assert.True(CommandLineParser.Parse(new[] { "/p", "x.pdf" }).Print);
            Assert.True(CommandLineParser.Parse(new[] { "--print", "x.pdf" }).Print);
        }

        [Fact]
        public void Parse_IgnoresUnknownSwitches()
        {
            Assert.Empty(CommandLineParser.Parse(new[] { "--verbose" }).Files);
        }
    }
}
