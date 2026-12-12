using System.Globalization;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Expands header and footer templates. Tokens: {page}, {total}, {date}, {file}.
    /// </summary>
    public static class HeaderFooterFormatter
    {
        /// <summary>Replaces the tokens in <paramref name="template"/> (in any letter case) for one page.</summary>
        /// <param name="template">The text with tokens.</param>
        /// <param name="pageNumber">The one-based page number, for {page}.</param>
        /// <param name="total">The number of pages, for {total}.</param>
        /// <param name="date">The date, in short form, for {date}.</param>
        /// <param name="fileName">The file name, for {file}.</param>
        public static string Format(string template, int pageNumber, int total, DateTimeOffset date, string fileName)
        {
            return template
                .Replace("{page}", pageNumber.ToString(CultureInfo.CurrentCulture), StringComparison.OrdinalIgnoreCase)
                .Replace("{total}", total.ToString(CultureInfo.CurrentCulture), StringComparison.OrdinalIgnoreCase)
                .Replace("{date}", date.ToString("d", CultureInfo.CurrentCulture), StringComparison.OrdinalIgnoreCase)
                .Replace("{file}", fileName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
