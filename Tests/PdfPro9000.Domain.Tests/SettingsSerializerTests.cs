using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class SettingsSerializerTests
    {
        [Fact]
        public void RoundTrip_KeepsValues()
        {
            var settings = new AppSettings { Theme = AppTheme.Dark, AuthorName = "Jay", InkWidth = 3, RecentFiles = { @"C:\a.pdf" } };
            settings.LastPages[@"C:\a.pdf"] = 4;

            var copy = SettingsSerializer.Deserialize(SettingsSerializer.Serialize(settings));

            Assert.Equal(AppTheme.Dark, copy.Theme);
            Assert.Equal("Jay", copy.AuthorName);
            Assert.Equal(new[] { @"C:\a.pdf" }, copy.RecentFiles);
            Assert.Equal(4, copy.LastPages[@"c:\A.PDF"]);
        }

        [Fact]
        public void Serialize_WritesEnumsAsNames()
        {
            Assert.Contains("\"FitWidth\"", SettingsSerializer.Serialize(new AppSettings()));
        }

        [Fact]
        public void Deserialize_FallsBackOnBadJson()
        {
            Assert.Equal(AppTheme.System, SettingsSerializer.Deserialize("{ not json").Theme);
        }

        [Fact]
        public void Deserialize_ClampsOutOfRangeValues()
        {
            var settings = SettingsSerializer.Deserialize("{\"InkWidth\": 500, \"TextSize\": 0, \"RecentFiles\": null, \"LastPages\": null}");

            Assert.Equal(20, settings.InkWidth);
            Assert.Equal(4, settings.TextSize);
            Assert.Empty(settings.RecentFiles);
            Assert.Empty(settings.LastPages);
        }

        [Fact]
        public void Clone_IsIndependent()
        {
            var settings = new AppSettings { RecentFiles = { "a" } };

            var clone = settings.Clone();
            clone.RecentFiles.Add("b");
            clone.LastPages["x"] = 1;

            Assert.Single(settings.RecentFiles);
            Assert.Empty(settings.LastPages);
        }
    }
}
