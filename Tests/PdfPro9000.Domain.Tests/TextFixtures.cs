using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Tests
{
    /// <summary>
    /// Builds page text with simple monospaced geometry: each character 10 pt wide and 12 pt tall.
    /// </summary>
    public static class TextFixtures
    {
        /// <summary>
        /// Lines of text laid out top-down starting at y = 700, separated by "\r\n" (which PDFium emits without boxes).
        /// </summary>
        public static PageText Lines(params string[] lines)
        {
            var chars = new List<TextChar>();
            for (var l = 0; l < lines.Length; l++)
            {
                if (l > 0)
                {
                    chars.Add(new TextChar('\r', default));
                    chars.Add(new TextChar('\n', default));
                }

                var top = 700 - (l * 20);
                for (var i = 0; i < lines[l].Length; i++)
                {
                    chars.Add(new TextChar(lines[l][i], new PdfRect(i * 10, top - 12, (i + 1) * 10, top)));
                }
            }

            return new PageText(0, chars);
        }
    }
}
