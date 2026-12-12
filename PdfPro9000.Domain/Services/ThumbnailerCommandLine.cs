using System.Globalization;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Reads the Linux thumbnailer's command line, <c>-s SIZE INPUT OUTPUT</c>, the form its
    /// <c>pdfpro9000.thumbnailer</c> file asks file managers to use (<c>-s %s %i %o</c>).
    /// </summary>
    public static class ThumbnailerCommandLine
    {
        /// <summary>The smallest size accepted, in pixels.</summary>
        public const int MinSize = 16;

        /// <summary>The largest size accepted, in pixels. File managers ask for 1024 at most.</summary>
        public const int MaxSize = 2048;

        /// <returns>The request, or null when the arguments aren't in that form or the size is out of range.</returns>
        public static ThumbnailRequest? Parse(IReadOnlyList<string> args)
        {
            if (args.Count != 4 || args[0] != "-s")
            {
                return null;
            }

            if (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var size) || size < MinSize || size > MaxSize)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(args[2]) || string.IsNullOrWhiteSpace(args[3]))
            {
                return null;
            }

            return new ThumbnailRequest(size, args[2], args[3]);
        }
    }
}
