using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Services
{
    /// <summary>
    /// Converts between PDFium's BGRA pixel buffers and Avalonia bitmaps, and loads and saves image files.
    /// </summary>
    public static class BitmapConversion
    {
        private const double MinPlausibleDpi = 50;
        private const double MaxPlausibleDpi = 1200;
        private const double DefaultDpi = 96;
        private const int JpegQuality = 92;

        /// <summary>Wraps rendered pixels in a bitmap. PDFium fills the background, so alpha is opaque.</summary>
        public static Bitmap ToBitmap(RenderedPage page, double dpi = DefaultDpi)
        {
            var handle = GCHandle.Alloc(page.Pixels, GCHandleType.Pinned);
            try
            {
                return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, handle.AddrOfPinnedObject(), new PixelSize(page.Width, page.Height), new Vector(dpi, dpi), page.Stride);
            }
            finally
            {
                handle.Free();
            }
        }

        /// <summary>Copies any bitmap into straight-alpha BGRA pixels.</summary>
        public static RenderedPage FromBitmap(Bitmap source)
        {
            var size = source.PixelSize;
            using var target = new WriteableBitmap(size, new Vector(DefaultDpi, DefaultDpi), PixelFormat.Bgra8888, AlphaFormat.Unpremul);
            using var frame = target.Lock();
            source.CopyPixels(frame);
            var stride = size.Width * 4;
            var pixels = new byte[stride * size.Height];
            for (var y = 0; y < size.Height; y++)
            {
                Marshal.Copy(frame.Address + (y * frame.RowBytes), pixels, y * stride, stride);
            }

            return new RenderedPage(pixels, size.Width, size.Height, stride);
        }

        /// <summary>
        /// Loads every frame of an image file (multi-page TIFF scans give several) with its resolution.
        /// Files that claim an implausible resolution are treated as 96 dpi so pages don't come out tiny or huge.
        /// </summary>
        public static IReadOnlyList<PageImage> LoadImageFile(string path)
        {
            if (TiffImageReader.IsTiff(path))
            {
                return TiffImageReader.Read(path).Select(p => new PageImage(p.Image, Plausible(p.DpiX), Plausible(p.DpiY))).ToArray();
            }

            var bytes = File.ReadAllBytes(path);
            using var stream = new MemoryStream(bytes);
            using var bitmap = new Bitmap(stream);
            var (dpiX, dpiY) = ImageDpiReader.Read(bytes);
            return new[] { new PageImage(FromBitmap(bitmap), Plausible(dpiX), Plausible(dpiY)) };
        }

        /// <summary>Loads the first frame of an image file as pixels.</summary>
        public static RenderedPage LoadFirstFrame(string path) => LoadImageFile(path)[0].Image;

        /// <summary>Saves pixels as PNG or JPEG, chosen by the file extension.</summary>
        public static void Save(RenderedPage page, double dpi, string path)
        {
            using var bitmap = ToBitmap(page, dpi);
            BitmapEncoderOptions options = Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg"
                ? new JpegBitmapEncoderOptions { Quality = JpegQuality }
                : PngBitmapEncoderOptions.Default;
            bitmap.Save(path, options);
        }

        private static double Plausible(double dpi) => dpi is >= MinPlausibleDpi and <= MaxPlausibleDpi ? dpi : DefaultDpi;
    }
}
