using PdfPro9000.Platform.Ocr;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Tests
{
    /// <summary>Behavior that differs between Windows and Linux: fonts found on the system and native library errors.</summary>
    public class CrossPlatformTests
    {
        [Fact]
        public void AUnicodeFont_IsFoundForGreekText()
        {
            Assert.NotNull(PdfFontLoader.UnicodeFont("Ωmega"));
        }

        [Fact]
        public void AMissingSystemLibrary_IsNamed_WithThePackageForGif()
        {
            var message = OcrService.MissingLibraryMessage(
                "Failed to load native library '/opt/pdfpro9000/libleptonica.so.6': libgif.so.7: cannot open shared object file: No such file or directory");

            Assert.Equal(
                "Text recognition needs the system library libgif.so.7, which isn't installed. Install it with your package manager, then try again. On Ubuntu or Debian it is in the libgif7 package.",
                message);
            Assert.DoesNotContain("libgif7", OcrService.MissingLibraryMessage("libwebp.so.7: cannot open shared object file"));
            Assert.Equal("Text recognition failed: other", OcrService.MissingLibraryMessage("other"));
        }
    }
}
