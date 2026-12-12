using System.Buffers.Binary;
using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Security;
using PdfPro9000.Thumbnailer;

namespace PdfPro9000.Platform.Tests
{
    public sealed class ThumbnailWriterTests : IDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("pdfpro9000-thumbnailer-tests").FullName;

        public void Dispose() => Directory.Delete(_folder, recursive: true);

        [Fact]
        public async Task Write_WritesAPngOfTheFirstPage()
        {
            var input = await SaveAsync("letter.pdf", await TestDocuments.WithPagesAsync("Thumbnail", "Second"));
            var output = Path.Combine(_folder, "out.png");

            Assert.Equal(ThumbnailWriter.Written, ThumbnailWriter.Write(new ThumbnailRequest(256, input, output)));

            var png = await File.ReadAllBytesAsync(output);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
            Assert.Equal((198, 256), PngSize(png));
        }

        [Fact]
        public async Task Write_UsesTheDisplayedShapeOfARotatedPage()
        {
            await using var document = await PdfiumDocument.OpenAsync(await TestDocuments.WithPagesAsync("Sideways"));
            await new PdfPageEditor(document).RotateAsync(new[] { 0 }, 1);
            var input = await SaveAsync("rotated.pdf", await document.SaveAsync());
            var output = Path.Combine(_folder, "out.png");

            Assert.Equal(ThumbnailWriter.Written, ThumbnailWriter.Write(new ThumbnailRequest(256, input, output)));
            Assert.Equal((256, 198), PngSize(await File.ReadAllBytesAsync(output)));
        }

        [Fact]
        public async Task Write_DoesNotDrawProtectedBrokenOrLargeFiles()
        {
            var bytes = await TestDocuments.WithPagesAsync("Secret");
            var locked = await new PdfSecurityEditor(new FixedClock()).ProtectAsync(bytes, new ProtectionOptions("pw", "pw", true, true, true), null);
            var output = Path.Combine(_folder, "out.png");

            Assert.Equal(ThumbnailWriter.NotDrawn, ThumbnailWriter.Write(new ThumbnailRequest(128, await SaveAsync("locked.pdf", locked), output)));
            Assert.Equal(ThumbnailWriter.NotDrawn, ThumbnailWriter.Write(new ThumbnailRequest(128, await SaveAsync("broken.pdf", [1, 2, 3]), output)));
            Assert.Equal(ThumbnailWriter.NotDrawn, ThumbnailWriter.Write(new ThumbnailRequest(128, await SaveAsync("large.pdf", bytes), output), maxInputBytes: bytes.Length - 1));
            Assert.False(File.Exists(output));
        }

        [Fact]
        public async Task Write_FailsWhenAFileCannotBeReadOrWritten()
        {
            var input = await SaveAsync("letter.pdf", await TestDocuments.WithPagesAsync("Page"));

            Assert.Equal(ThumbnailWriter.Failed, ThumbnailWriter.Write(new ThumbnailRequest(128, Path.Combine(_folder, "missing.pdf"), Path.Combine(_folder, "out.png"))));
            Assert.Equal(ThumbnailWriter.Failed, ThumbnailWriter.Write(new ThumbnailRequest(128, input, Path.Combine(_folder, "no such folder", "out.png"))));
        }

        private async Task<string> SaveAsync(string name, byte[] bytes)
        {
            var path = Path.Combine(_folder, name);
            await File.WriteAllBytesAsync(path, bytes);
            return path;
        }

        private static (int Width, int Height) PngSize(byte[] png) =>
            (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
    }
}
