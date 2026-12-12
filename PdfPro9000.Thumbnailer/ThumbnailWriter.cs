using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Thumbnailer
{
    /// <summary>
    /// Does what a file manager asked: reads the PDF, draws page 1 and writes the PNG. Returns the exit code, because
    /// file managers treat anything other than <see cref="Written"/> as "no thumbnail" and show the generic icon.
    /// </summary>
    internal static class ThumbnailWriter
    {
        /// <summary>The thumbnail was written.</summary>
        public const int Written = 0;

        /// <summary>The file couldn't be drawn: not a PDF, damaged, password-protected, or too large.</summary>
        public const int NotDrawn = 1;

        /// <summary>The command line was wrong, or a file couldn't be read or written.</summary>
        public const int Failed = 2;

        /// <summary>Files larger than this aren't drawn, the same limit as the Explorer thumbnail handler.</summary>
        public const long MaxInputBytes = 256L * 1024 * 1024;

        /// <summary>
        /// Writes the thumbnail <paramref name="request"/> asks for. Files larger than <paramref name="maxInputBytes"/>
        /// aren't read.
        /// </summary>
        /// <returns><see cref="Written"/>, <see cref="NotDrawn"/> or <see cref="Failed"/>.</returns>
        public static int Write(ThumbnailRequest request, long maxInputBytes = MaxInputBytes)
        {
            try
            {
                var input = new FileInfo(request.InputPath);
                if (input.Length > maxInputBytes)
                {
                    return NotDrawn;
                }

                var image = FirstPageRenderer.Render(File.ReadAllBytes(input.FullName), request.Size);
                if (image is null)
                {
                    return NotDrawn;
                }

                var (pixels, width, height) = image.Value;
                File.WriteAllBytes(request.OutputPath, PngEncoder.EncodeBgrx(pixels, width, height));
                return Written;
            }
            catch (IOException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return Failed;
            }
            catch (UnauthorizedAccessException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return Failed;
            }
        }
    }
}
