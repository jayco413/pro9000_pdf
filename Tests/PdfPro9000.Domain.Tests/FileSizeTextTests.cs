using System.Globalization;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class FileSizeTextTests
    {
        [Theory]
        [InlineData(512, "512 bytes")]
        [InlineData(1024, "1 KB")]
        [InlineData(839_680, "820 KB")]
        [InlineData(3_565_158, "3.4 MB")]
        [InlineData(52_428_800, "50 MB")]
        public void Formats(long bytes, string expected)
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            try
            {
                Assert.Equal(expected, FileSizeText.Format(bytes));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        [Theory]
        [InlineData(1000, 250, 75)]
        [InlineData(1000, 1000, 0)]
        [InlineData(0, 0, 0)]
        public void PercentSaved(long before, long after, int expected)
        {
            Assert.Equal(expected, FileSizeText.PercentSaved(before, after));
        }
    }
}
