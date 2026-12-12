using System.Runtime.InteropServices.Marshalling;

namespace PdfPro9000.ShellExtension
{
    /// <summary>
    /// The thumbnail provider Explorer creates for each PDF: it receives the file's contents, then returns a bitmap
    /// of the first page.
    /// </summary>
    [GeneratedComClass]
    internal sealed partial class PdfThumbnailProvider : IInitializeWithStream, IThumbnailProvider
    {
        private const int AlphaTypeRgb = 1;
        private byte[]? _pdf;

        public int Initialize(IntPtr stream, uint mode)
        {
            if (_pdf is not null)
            {
                return HResults.Unexpected;
            }

            _pdf = ComStreamReader.ReadAll(stream);
            return _pdf is null ? HResults.Fail : HResults.Ok;
        }

        public unsafe int GetThumbnail(uint size, out IntPtr bitmap, out int alphaType)
        {
            bitmap = IntPtr.Zero;
            alphaType = AlphaTypeRgb;
            if (_pdf is null || size == 0)
            {
                return HResults.Unexpected;
            }

            var image = PdfThumbnailRenderer.Render(_pdf, (int)Math.Min(size, 2560));
            if (image is null)
            {
                return HResults.Fail;
            }

            var header = new BitmapInfoHeader
            {
                Size = sizeof(BitmapInfoHeader),
                Width = image.Width,
                Height = -image.Height,
                Planes = 1,
                BitCount = 32,
            };
            var handle = NativeMethods.CreateDIBSection(IntPtr.Zero, &header, 0, out var bits, IntPtr.Zero, 0);
            if (handle == IntPtr.Zero || bits == IntPtr.Zero)
            {
                return HResults.Fail;
            }

            // PDFium leaves the unused fourth byte as is; set it opaque so the bitmap is valid however it's read.
            var pixels = image.Pixels;
            for (var i = 3; i < pixels.Length; i += 4)
            {
                pixels[i] = 0xFF;
            }

            pixels.AsSpan().CopyTo(new Span<byte>((void*)bits, pixels.Length));
            bitmap = handle;
            return HResults.Ok;
        }
    }
}
