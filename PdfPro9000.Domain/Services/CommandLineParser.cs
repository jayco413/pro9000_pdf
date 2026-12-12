using System.Globalization;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Parses the command line: file paths, <c>--page N</c> (or the PDF open-parameters form <c>/A page=N</c>) and <c>--print</c>.
    /// </summary>
    public static class CommandLineParser
    {
        /// <summary>Reads the files to open, the page to open at and whether to print. Unknown <c>--</c> options are ignored, and a page that isn't a positive number is ignored.</summary>
        public static StartupRequest Parse(IReadOnlyList<string> args)
        {
            var files = new List<string>();
            int? page = null;
            var print = false;
            for (var i = 0; i < args.Count; i++)
            {
                var arg = args[i];
                if (arg.Equals("--print", StringComparison.OrdinalIgnoreCase) || arg.Equals("/p", StringComparison.OrdinalIgnoreCase))
                {
                    print = true;
                }
                else if (arg.Equals("--page", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
                {
                    page = ParsePage(args[++i]) ?? page;
                }
                else if (arg.StartsWith("--page=", StringComparison.OrdinalIgnoreCase))
                {
                    page = ParsePage(arg["--page=".Length..]) ?? page;
                }
                else if (arg.Equals("/A", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
                {
                    page = ParseOpenParameters(args[++i]) ?? page;
                }
                else if (!arg.StartsWith("--", StringComparison.Ordinal) && arg.Length > 0)
                {
                    files.Add(arg.Trim('"'));
                }
            }

            return new StartupRequest(files, page, print);
        }

        private static int? ParsePage(string text) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var page) && page > 0 ? page : null;

        /// <summary>
        /// Reads the page from PDF open parameters such as <c>page=3&amp;zoom=100</c>.
        /// </summary>
        private static int? ParseOpenParameters(string text)
        {
            foreach (var pair in text.Trim('"').Split('&', '#'))
            {
                var parts = pair.Split('=', 2);
                if (parts.Length == 2 && parts[0].Trim().Equals("page", StringComparison.OrdinalIgnoreCase))
                {
                    return ParsePage(parts[1].Trim());
                }
            }

            return null;
        }
    }
}
