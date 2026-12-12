using PdfPro9000.Domain.Services;

namespace PdfPro9000.Thumbnailer
{
    /// <summary>
    /// Entry point: <c>pdfpro9000-thumbnailer -s SIZE INPUT OUTPUT</c> writes a PNG of the PDF's first page. Exit codes:
    /// 0 written, 1 not drawable (not a PDF, damaged, password-protected, over 256 MB), 2 bad arguments or a file
    /// couldn't be read or written.
    /// </summary>
    public static class Program
    {
        /// <summary>Renders the thumbnail the arguments ask for.</summary>
        public static int Main(string[] args)
        {
            var request = ThumbnailerCommandLine.Parse(args);
            if (request is null)
            {
                Console.Error.WriteLine("Usage: pdfpro9000-thumbnailer -s SIZE INPUT.pdf OUTPUT.png");
                return ThumbnailWriter.Failed;
            }

            return ThumbnailWriter.Write(request);
        }
    }
}
