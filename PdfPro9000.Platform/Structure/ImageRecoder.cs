using SkiaSharp;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Decodes, scales and re-encodes image pixels with SkiaSharp. Pixels are 8-bit gray (1 component) or RGB
    /// (3 components), row by row with no padding, as PDF stores them.
    /// </summary>
    internal static class ImageRecoder
    {
        /// <summary>Decodes a baseline or progressive JPEG to gray or RGB pixels, or null when it can't be read.</summary>
        public static byte[]? DecodeJpeg(byte[] jpeg, int components, out int width, out int height)
        {
            width = height = 0;
            using var bitmap = SKBitmap.Decode(jpeg);
            if (bitmap is null)
            {
                return null;
            }

            width = bitmap.Width;
            height = bitmap.Height;
            return FromBitmap(bitmap, components);
        }

        /// <summary>Scales pixels to the new size with a smooth filter.</summary>
        public static byte[] Resize(byte[] pixels, int components, int width, int height, int newWidth, int newHeight)
        {
            using var source = ToBitmap(pixels, components, width, height);
            using var scaled = source.Resize(new SKImageInfo(newWidth, newHeight, SKColorType.Rgba8888, SKAlphaType.Opaque), new SKSamplingOptions(SKCubicResampler.Mitchell))
                ?? throw new InvalidOperationException("The image couldn't be scaled.");
            return FromBitmap(scaled, components);
        }

        /// <summary>Encodes pixels as a JPEG (grayscale for one component).</summary>
        public static byte[] EncodeJpeg(byte[] pixels, int components, int width, int height, int quality)
        {
            using var bitmap = components == 1
                ? Gray(pixels, width, height)
                : ToBitmap(pixels, components, width, height);
            using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, Math.Clamp(quality, 1, 100))
                ?? throw new InvalidOperationException("The image couldn't be encoded.");
            return data.ToArray();
        }

        private static SKBitmap Gray(byte[] pixels, int width, int height)
        {
            var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Gray8, SKAlphaType.Opaque));
            Copy(pixels, bitmap, width);
            return bitmap;
        }

        private static SKBitmap ToBitmap(byte[] pixels, int components, int width, int height)
        {
            var rgba = new byte[width * height * 4];
            for (int i = 0, j = 0; j < rgba.Length; i += components, j += 4)
            {
                rgba[j] = pixels[i];
                rgba[j + 1] = pixels[i + (components == 3 ? 1 : 0)];
                rgba[j + 2] = pixels[i + (components == 3 ? 2 : 0)];
                rgba[j + 3] = 255;
            }

            var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
            Copy(rgba, bitmap, width * 4);
            return bitmap;
        }

        private static void Copy(byte[] source, SKBitmap bitmap, int rowBytes)
        {
            var target = bitmap.GetPixelSpan();
            var stride = bitmap.RowBytes;
            for (var y = 0; y < bitmap.Height; y++)
            {
                source.AsSpan(y * rowBytes, rowBytes).CopyTo(target.Slice(y * stride, rowBytes));
            }
        }

        private static byte[] FromBitmap(SKBitmap bitmap, int components)
        {
            using var rgba = bitmap.ColorType == SKColorType.Rgba8888 ? null : bitmap.Copy(SKColorType.Rgba8888);
            var source = rgba ?? bitmap;
            var span = source.GetPixelSpan();
            var stride = source.RowBytes;
            var result = new byte[source.Width * source.Height * components];
            var k = 0;
            for (var y = 0; y < source.Height; y++)
            {
                var row = span.Slice(y * stride, source.Width * 4);
                for (var x = 0; x < source.Width; x++)
                {
                    result[k++] = row[x * 4];
                    if (components == 3)
                    {
                        result[k++] = row[(x * 4) + 1];
                        result[k++] = row[(x * 4) + 2];
                    }
                }
            }

            return result;
        }
    }
}
