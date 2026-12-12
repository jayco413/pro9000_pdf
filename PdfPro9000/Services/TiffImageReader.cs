using BitMiracle.LibTiff.Classic;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Services
{
    /// <summary>
    /// Reads every page of a TIFF file (scanners often save multi-page TIFFs) with LibTiff.NET.
    /// </summary>
    public static class TiffImageReader
    {
        private const double CentimetersPerInch = 2.54;

        /// <summary>True when the file has a .tif or .tiff extension.</summary>
        public static bool IsTiff(string path) => Path.GetExtension(path).ToLowerInvariant() is ".tif" or ".tiff";

        /// <summary>Reads every page of the TIFF as pixels.</summary>
        /// <returns>Each page with its resolution in dots per inch; zero when the file doesn't record it.</returns>
        /// <exception cref="InvalidDataException">The file or one of its pages can't be read.</exception>
        public static IReadOnlyList<(RenderedPage Image, double DpiX, double DpiY)> Read(string path)
        {
            using var tiff = Tiff.Open(path, "r") ?? throw new InvalidDataException("The file isn't a TIFF image this app can read.");
            var pages = new List<(RenderedPage, double, double)>();
            do
            {
                var width = tiff.GetField(TiffTag.IMAGEWIDTH)[0].ToInt();
                var height = tiff.GetField(TiffTag.IMAGELENGTH)[0].ToInt();
                var raster = new int[width * height];
                if (!tiff.ReadRGBAImageOriented(width, height, raster, Orientation.TOPLEFT))
                {
                    throw new InvalidDataException("A page of the TIFF image couldn't be read.");
                }

                // LibTiff packs each pixel as A, B, G, R from the high byte down; the PDF builder wants B, G, R, A.
                var stride = width * 4;
                var pixels = new byte[stride * height];
                for (var i = 0; i < raster.Length; i++)
                {
                    var abgr = raster[i];
                    var p = i * 4;
                    pixels[p] = (byte)(abgr >> 16);
                    pixels[p + 1] = (byte)(abgr >> 8);
                    pixels[p + 2] = (byte)abgr;
                    pixels[p + 3] = (byte)(abgr >> 24);
                }

                var (dpiX, dpiY) = Resolution(tiff);
                pages.Add((new RenderedPage(pixels, width, height, stride), dpiX, dpiY));
            }
            while (tiff.ReadDirectory());

            return pages;
        }

        private static (double, double) Resolution(Tiff tiff)
        {
            var x = tiff.GetField(TiffTag.XRESOLUTION)?[0].ToDouble() ?? 0;
            var y = tiff.GetField(TiffTag.YRESOLUTION)?[0].ToDouble() ?? 0;
            var unit = tiff.GetField(TiffTag.RESOLUTIONUNIT)?[0].ToInt() ?? (int)ResUnit.INCH;
            return unit == (int)ResUnit.CENTIMETER ? (x * CentimetersPerInch, y * CentimetersPerInch) : (x, y);
        }
    }
}
