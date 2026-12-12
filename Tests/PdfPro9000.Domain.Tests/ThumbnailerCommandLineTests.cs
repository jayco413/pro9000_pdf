using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class ThumbnailerCommandLineTests
    {
        [Fact]
        public void Parse_ReadsSizeInputAndOutput()
        {
            var request = ThumbnailerCommandLine.Parse(["-s", "256", "/home/a/My File.pdf", "/tmp/out.png"]);

            Assert.Equal(new ThumbnailRequest(256, "/home/a/My File.pdf", "/tmp/out.png"), request);
        }

        [Theory]
        [InlineData("-s", "15", "in.pdf", "out.png")]
        [InlineData("-s", "2049", "in.pdf", "out.png")]
        [InlineData("-s", "-128", "in.pdf", "out.png")]
        [InlineData("-s", "1e3", "in.pdf", "out.png")]
        [InlineData("-x", "128", "in.pdf", "out.png")]
        [InlineData("-s", "128", "", "out.png")]
        [InlineData("-s", "128", "in.pdf", " ")]
        public void Parse_RejectsBadArguments(string flag, string size, string input, string output)
        {
            Assert.Null(ThumbnailerCommandLine.Parse([flag, size, input, output]));
        }

        [Fact]
        public void Parse_RejectsTheWrongNumberOfArguments()
        {
            Assert.Null(ThumbnailerCommandLine.Parse([]));
            Assert.Null(ThumbnailerCommandLine.Parse(["-s", "128", "in.pdf"]));
            Assert.Null(ThumbnailerCommandLine.Parse(["-s", "128", "in.pdf", "out.png", "extra"]));
        }

        [Fact]
        public void Parse_AcceptsTheLimits()
        {
            Assert.Equal(16, ThumbnailerCommandLine.Parse(["-s", "16", "a", "b"])!.Size);
            Assert.Equal(2048, ThumbnailerCommandLine.Parse(["-s", "2048", "a", "b"])!.Size);
        }
    }
}
