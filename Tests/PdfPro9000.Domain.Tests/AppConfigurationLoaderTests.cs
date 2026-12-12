using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class AppConfigurationLoaderTests
    {
        [Fact]
        public void Merge_LaterDocumentsOverrideKeys()
        {
            var config = AppConfigurationLoader.Merge(new[]
            {
                "{ \"FeedbackUrl\": \"https://a\", \"MaxRecentFiles\": 5 }",
                "{ // comment\n \"MaxRecentFiles\": 8, }",
            });

            Assert.Equal("https://a", config.FeedbackUrl);
            Assert.Equal(8, config.MaxRecentFiles);
        }

        [Fact]
        public void Load_ReadsEnvironmentFile()
        {
            var dir = Directory.CreateTempSubdirectory("pdfpro9000-config");
            try
            {
                File.WriteAllText(Path.Combine(dir.FullName, "appsettings.json"), "{ \"RedactionDpi\": 150 }");
                File.WriteAllText(Path.Combine(dir.FullName, "appsettings.Test.json"), "{ \"RedactionDpi\": 300 }");

                Assert.Equal(300, AppConfigurationLoader.Load(dir.FullName, "Test").RedactionDpi);
                Assert.Equal(150, AppConfigurationLoader.Load(dir.FullName, null).RedactionDpi);
            }
            finally
            {
                dir.Delete(true);
            }
        }

        [Fact]
        public void Merge_EmptyGivesDefaults()
        {
            Assert.Equal(4096, AppConfigurationLoader.Merge(Array.Empty<string>()).MaxRenderPixels);
        }
    }
}
