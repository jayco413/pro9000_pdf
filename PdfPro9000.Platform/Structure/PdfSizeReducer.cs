using System.Security.Cryptography;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.Filters;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Makes a document smaller: scales images down to the detail they are actually shown at and saves them as JPEG,
    /// merges identical images, compresses uncompressed streams and drops objects nothing uses. Works on complete file
    /// bytes with PDFsharp.
    /// </summary>
    public sealed class PdfSizeReducer
    {
        /// <summary>Reduces the document's size; the result keeps the original bytes when nothing could be saved.</summary>
        public Task<ReduceSizeResult> ReduceAsync(byte[] bytes, string? password, ReduceSizeOptions options) => Task.Run(() =>
        {
            ArgumentNullException.ThrowIfNull(bytes);
            ArgumentNullException.ThrowIfNull(options);
            using var document = PdfSharpFiles.Open(bytes, password);
            var catalog = new ImageCatalog();
            var scanner = new ImageUsageScanner();
            foreach (var page in document.Pages)
            {
                var resolver = new PdfXObjectResolver(Deref(page.Elements["/Resources"]) as PdfDictionary, null, catalog);
                scanner.Scan(PdfXObjectResolver.ReadContent(PageContent(page), catalog), resolver, AffineMatrix.Identity);
            }

            var resampled = 0;
            if (!catalog.ScanIncomplete)
            {
                foreach (var (id, image) in catalog.Images)
                {
                    if (scanner.Largest.TryGetValue(id, out var drawn) && TryResample(image, drawn.Width, drawn.Height, options))
                    {
                        resampled++;
                    }
                }
            }

            MergeDuplicateImages(catalog);
            CompressStreams(document);
            document.Options.CompressContentStreams = true;
            document.Options.FlateEncodeMode = PdfFlateEncodeMode.BestCompression;
            var result = PdfSharpFiles.Save(document);
            return result.LongLength < bytes.LongLength
                ? new ReduceSizeResult(result, bytes.LongLength, resampled)
                : new ReduceSizeResult(bytes, bytes.LongLength, 0);
        });

        /// <summary>
        /// Scales one image down when it is much sharper than the target, keeping only a smaller result. Only plain
        /// 8-bit gray and RGB images (JPEG or Flate) are changed; masks, palettes, CMYK and exotic encodings are left.
        /// </summary>
        private static bool TryResample(PdfDictionary image, double drawnWidth, double drawnHeight, ReduceSizeOptions options)
        {
            var stream = image.Stream;
            var width = image.Elements.GetInteger("/Width");
            var height = image.Elements.GetInteger("/Height");
            var components = Components(image);
            if (stream?.Value is not { Length: > 0 } encoded || components == 0 || width < 1 || height < 1
                || image.Elements.GetInteger("/BitsPerComponent") != 8
                || image.Elements.GetBoolean("/ImageMask") || image.Elements.ContainsKey("/Mask") || image.Elements.ContainsKey("/Decode"))
            {
                return false;
            }

            if (ImageResamplePlanner.Plan(width, height, drawnWidth, drawnHeight, options) is not { } size)
            {
                return false;
            }

            var pixels = Decode(image, encoded, components, width, height);
            if (pixels is null)
            {
                return false;
            }

            var smask = Deref(image.Elements["/SMask"]) as PdfDictionary;
            byte[]? maskPixels = null;
            if (smask is not null)
            {
                // A soft mask is gray at its own size; it must be readable to be scaled along with the image.
                var maskWidth = smask.Elements.GetInteger("/Width");
                var maskHeight = smask.Elements.GetInteger("/Height");
                if (smask.Stream?.Value is not { } maskEncoded || smask.Elements.GetInteger("/BitsPerComponent") != 8 || maskWidth < 1 || maskHeight < 1
                    || Decode(smask, maskEncoded, 1, maskWidth, maskHeight) is not { } mask)
                {
                    return false;
                }

                maskPixels = ImageRecoder.Resize(mask, 1, maskWidth, maskHeight, size.Width, size.Height);
            }

            var scaled = ImageRecoder.Resize(pixels, components, width, height, size.Width, size.Height);
            var jpeg = ImageRecoder.EncodeJpeg(scaled, components, size.Width, size.Height, options.JpegQuality);
            if (jpeg.Length >= encoded.Length && maskPixels is null)
            {
                return false;
            }

            stream.Value = jpeg;
            image.Elements["/Filter"] = new PdfName("/DCTDecode");
            image.Elements.Remove("/DecodeParms");
            image.Elements["/Width"] = new PdfInteger(size.Width);
            image.Elements["/Height"] = new PdfInteger(size.Height);
            if (smask is not null && maskPixels is not null)
            {
                smask.Stream!.Value = Filtering.FlateDecode.Encode(maskPixels, PdfFlateEncodeMode.BestCompression);
                smask.Elements["/Filter"] = new PdfName("/FlateDecode");
                smask.Elements.Remove("/DecodeParms");
                smask.Elements["/Width"] = new PdfInteger(size.Width);
                smask.Elements["/Height"] = new PdfInteger(size.Height);
            }

            return true;
        }

        /// <summary>The image's pixels, or null when its encoding isn't one this can read exactly.</summary>
        private static byte[]? Decode(PdfDictionary image, byte[] encoded, int components, int width, int height)
        {
            var filter = Deref(image.Elements["/Filter"]);
            if (filter is PdfArray { Elements.Count: 1 } single)
            {
                filter = Deref(single.Elements[0]);
            }

            var name = (filter as PdfName)?.Value;
            byte[]? pixels;
            switch (name)
            {
                case "/DCTDecode":
                    pixels = ImageRecoder.DecodeJpeg(encoded, components, out var jpegWidth, out var jpegHeight);
                    if (jpegWidth != width || jpegHeight != height)
                    {
                        return null;
                    }

                    break;
                case "/FlateDecode":
                case null when filter is null:
                    try
                    {
                        pixels = filter is null ? encoded : Filtering.Decode(encoded, filter, Deref(image.Elements["/DecodeParms"]));
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or NotImplementedException)
                    {
                        return null;
                    }

                    break;
                default:
                    return null;
            }

            // A length that doesn't match exactly (a PNG predictor left in, damaged data) means the pixels can't be trusted.
            return pixels is not null && pixels.LongLength == (long)width * height * components ? pixels : null;
        }

        /// <summary>1 for gray, 3 for RGB (device or ICC-based); 0 for anything else.</summary>
        private static int Components(PdfDictionary image)
        {
            var space = Deref(image.Elements["/ColorSpace"]);
            switch (space)
            {
                case PdfName { Value: "/DeviceGray" }:
                    return 1;
                case PdfName { Value: "/DeviceRGB" }:
                    return 3;
                case PdfArray { Elements.Count: 2 } array when (Deref(array.Elements[0]) as PdfName)?.Value == "/ICCBased"
                                                             && Deref(array.Elements[1]) is PdfDictionary profile:
                    return profile.Elements.GetInteger("/N") is var n && n is 1 or 3 ? n : 0;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// Points every name for an image whose bytes and settings match an earlier one at that earlier image, so the
        /// copy is no longer used and is left out when the file is saved.
        /// </summary>
        private static void MergeDuplicateImages(ImageCatalog catalog)
        {
            var first = new Dictionary<string, PdfReference>();
            var replace = new Dictionary<int, PdfReference>();
            foreach (var (id, image) in catalog.Images.OrderBy(entry => entry.Key))
            {
                if (image.Stream?.Value is not { } data || image.Reference is null)
                {
                    continue;
                }

                var key = Convert.ToHexString(SHA256.HashData(data)) + "|" + string.Join(";", image.Elements
                    .Where(element => element.Key != "/Length")
                    .OrderBy(element => element.Key, StringComparer.Ordinal)
                    .Select(element => element.Key + "=" + element.Value));
                if (!first.TryAdd(key, image.Reference))
                {
                    replace[id] = first[key];
                }
            }

            if (replace.Count == 0)
            {
                return;
            }

            foreach (var xObjects in catalog.XObjectDictionaries)
            {
                foreach (var name in xObjects.Elements.Keys.ToArray())
                {
                    if (xObjects.Elements[name] is PdfReference reference && replace.TryGetValue(reference.ObjectNumber, out var kept))
                    {
                        xObjects.Elements[name] = kept;
                    }
                }
            }
        }

        /// <summary>Flate-compresses streams saved without any filter, when that makes them smaller.</summary>
        private static void CompressStreams(PdfDocument document)
        {
            foreach (var item in document.Internals.GetAllObjects())
            {
                if (item is PdfDictionary { Stream: { } stream } dictionary && !dictionary.Elements.ContainsKey("/Filter")
                    && stream.Value is { Length: > 64 } raw)
                {
                    var packed = Filtering.FlateDecode.Encode(raw, PdfFlateEncodeMode.BestCompression);
                    if (packed.Length < raw.Length)
                    {
                        stream.Value = packed;
                        dictionary.Elements["/Filter"] = new PdfName("/FlateDecode");
                    }
                }
            }
        }

        /// <summary>A page's content, joining an array of content streams as PDF readers do.</summary>
        private static byte[]? PageContent(PdfPage page)
        {
            var contents = Deref(page.Elements["/Contents"]);
            if (contents is PdfDictionary { Stream: { } single })
            {
                return single.UnfilteredValue;
            }

            if (contents is not PdfArray array)
            {
                return null;
            }

            using var joined = new MemoryStream();
            foreach (var part in array.Elements)
            {
                if (Deref(part) is PdfDictionary { Stream: { } stream })
                {
                    joined.Write(stream.UnfilteredValue);
                    joined.WriteByte((byte)'\n');
                }
            }

            return joined.ToArray();
        }

        private static PdfItem? Deref(PdfItem? item) => item is PdfReference reference ? reference.Value : item;
    }
}
