using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Structure;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using SkiaSharp;

namespace PdfPro9000.Platform.Tests
{
    public class PdfSizeReducerTests
    {
        private static readonly PdfSizeReducer Reducer = new();

        [Fact]
        public async Task SharpJpeg_IsScaledDownAndStillShown()
        {
            var source = ImagePdf(Picture(2400, 2400, SKEncodedImageFormat.Jpeg), drawnPoints: 144);

            var result = await Reducer.ReduceAsync(source, null, ReduceSizeOptions.Balanced);

            Assert.True(result.IsSmaller);
            Assert.Equal(1, result.ImagesResampled);
            var (width, height) = Assert.Single(ImageSizes(result.Bytes));
            Assert.InRange(width, 290, 310);
            Assert.InRange(height, 290, 310);
            Assert.True(await ColoredPixelsAsync(result.Bytes) > 5000);
        }

        [Fact]
        public async Task PngWithTransparency_KeepsItsMask()
        {
            var source = ImagePdf(Picture(1600, 1600, SKEncodedImageFormat.Png, transparentCorner: true), drawnPoints: 144);

            var result = await Reducer.ReduceAsync(source, null, ReduceSizeOptions.Balanced);

            Assert.Equal(1, result.ImagesResampled);
            Assert.True(await ColoredPixelsAsync(result.Bytes) > 3000);

            // The transparent corner (72-108 points) still shows the white page.
            var corner = new PixelRegion(76, 76, 28, 28);
            Assert.Equal(0, await ColoredPixelsAsync(source, corner));
            Assert.Equal(0, await ColoredPixelsAsync(result.Bytes, corner));
        }

        [Fact]
        public async Task ImageNearTheTarget_IsLeftAlone()
        {
            var source = ImagePdf(Picture(300, 300, SKEncodedImageFormat.Jpeg), drawnPoints: 144);

            var result = await Reducer.ReduceAsync(source, null, ReduceSizeOptions.Balanced);

            Assert.Equal(0, result.ImagesResampled);
            Assert.Equal((300, 300), Assert.Single(ImageSizes(result.Bytes)));
        }

        [Fact]
        public async Task DuplicateImages_AreMerged()
        {
            var picture = Picture(400, 400, SKEncodedImageFormat.Png);
            var source = Combine(ImagePdf(picture, drawnPoints: 144), ImagePdf(picture, drawnPoints: 144));
            Assert.Equal(2, ImageSizes(source).Count);

            var result = await Reducer.ReduceAsync(source, null, ReduceSizeOptions.Balanced with { TargetPpi = 600 });

            Assert.Single(ImageSizes(result.Bytes));
            Assert.True(result.IsSmaller);
        }

        [Fact]
        public async Task NothingToSave_ReturnsTheOriginal()
        {
            var source = ImagePdf(Picture(200, 200, SKEncodedImageFormat.Jpeg), drawnPoints: 144);
            var once = await Reducer.ReduceAsync(source, null, ReduceSizeOptions.Balanced);

            var twice = await Reducer.ReduceAsync(once.Bytes, null, ReduceSizeOptions.Balanced);

            Assert.False(twice.IsSmaller);
            Assert.Same(once.Bytes, twice.Bytes);
        }

        /// <summary>A colorful picture with detail everywhere, so JPEG can't make it trivially small.</summary>
        private static byte[] Picture(int width, int height, SKEncodedImageFormat format, bool transparentCorner = false)
        {
            using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            var random = new Random(7);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var alpha = transparentCorner && x < width / 4 && y < height / 4 ? (byte)0 : (byte)255;
                    bitmap.SetPixel(x, y, new SKColor((byte)(x * 255 / width), (byte)(y * 255 / height), (byte)random.Next(60, 200), alpha));
                }
            }

            using var data = bitmap.Encode(format, 90);
            return data.ToArray();
        }

        /// <summary>A 4-inch page drawing the picture at <paramref name="drawnPoints"/> from its top-left.</summary>
        private static byte[] ImagePdf(byte[] picture, double drawnPoints)
        {
            using var document = new PdfDocument();
            var page = document.AddPage();
            page.Width = XUnit.FromPoint(288);
            page.Height = XUnit.FromPoint(288);
            using (var graphics = XGraphics.FromPdfPage(page))
            using (var image = XImage.FromStream(new MemoryStream(picture)))
            {
                graphics.DrawImage(image, 72, 72, drawnPoints, drawnPoints);
            }

            using var output = new MemoryStream();
            document.Save(output, false);
            return output.ToArray();
        }

        /// <summary>Joins documents page by page; each keeps its own copy of its images, as merged files do.</summary>
        private static byte[] Combine(params byte[][] parts)
        {
            using var document = new PdfDocument();
            foreach (var part in parts)
            {
                using var source = PdfReader.Open(new MemoryStream(part), PdfDocumentOpenMode.Import);
                document.AddPage(source.Pages[0]);
            }

            using var output = new MemoryStream();
            document.Save(output, false);
            return output.ToArray();
        }

        private static List<(int Width, int Height)> ImageSizes(byte[] bytes)
        {
            using var document = PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import);
            var result = new List<(int, int)>();
            for (var i = 0; i < document.Internals.GetAllObjects().Length; i++)
            {
                if (document.Internals.GetAllObjects()[i] is PdfDictionary dictionary && dictionary.Elements.GetName("/Subtype") == "/Image"
                    && !IsMask(document, dictionary))
                {
                    result.Add((dictionary.Elements.GetInteger("/Width"), dictionary.Elements.GetInteger("/Height")));
                }
            }

            return result;
        }

        private static bool IsMask(PdfDocument document, PdfDictionary image) =>
            document.Internals.GetAllObjects().OfType<PdfDictionary>().Any(other =>
                other.Elements["/SMask"] is PdfSharp.Pdf.Advanced.PdfReference reference && reference.Value == image);

        /// <summary>Counts clearly colored (not white or gray) pixels on page 1 at 1:1, or inside a pixel region.</summary>
        private static async Task<int> ColoredPixelsAsync(byte[] bytes, PixelRegion? region = null)
        {
            await using var document = await PdfiumDocument.OpenAsync(bytes);
            var info = (await document.GetPagesAsync())[0];
            var (width, height) = PdfiumDocument.PixelSize(info, 1.0);
            var area = region ?? new PixelRegion(0, 0, width, height);
            var page = await document.RenderAsync(0, 1.0, area, new RenderOptions(IncludeForms: false, ForPrinting: true));
            var count = 0;
            for (var i = 0; i + 3 < page.Pixels.Length; i += 4)
            {
                int b = page.Pixels[i], g = page.Pixels[i + 1], r = page.Pixels[i + 2];
                count += Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 40 ? 1 : 0;
            }

            return count;
        }
    }
}
