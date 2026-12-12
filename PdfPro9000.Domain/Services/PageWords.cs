using System.Text;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Groups a page's characters into words with boxes, and finds runs of underscores (fill-in blanks).
    /// </summary>
    public static class PageWords
    {
        private const int MinBlankLength = 3;

        /// <summary>The page's words, in reading order. Underscores end a word and never belong to one.</summary>
        public static IReadOnlyList<PlacedWord> Words(PageText text)
        {
            ArgumentNullException.ThrowIfNull(text);
            var words = new List<PlacedWord>();
            var builder = new StringBuilder();
            PdfRect box = default;
            TextChar? previous = null;
            foreach (var c in text.Chars)
            {
                var breaks = char.IsWhiteSpace(c.Value) || char.IsControl(c.Value) || c.Value == '_' || c.Box.IsEmpty;
                if (!breaks && previous is { } p && builder.Length > 0 && !SameWord(p.Box, c.Box))
                {
                    words.Add(new PlacedWord(builder.ToString(), box));
                    builder.Clear();
                }

                if (breaks)
                {
                    if (builder.Length > 0)
                    {
                        words.Add(new PlacedWord(builder.ToString(), box));
                        builder.Clear();
                    }

                    previous = null;
                    continue;
                }

                box = builder.Length == 0 ? c.Box : Union(box, c.Box);
                builder.Append(c.Value);
                previous = c;
            }

            if (builder.Length > 0)
            {
                words.Add(new PlacedWord(builder.ToString(), box));
            }

            return words;
        }

        /// <summary>The boxes of runs of three or more underscores on one line, like "Name: ________".</summary>
        public static IReadOnlyList<PdfRect> Blanks(PageText text)
        {
            ArgumentNullException.ThrowIfNull(text);
            var blanks = new List<PdfRect>();
            var count = 0;
            PdfRect box = default;
            TextChar? previous = null;
            foreach (var c in text.Chars)
            {
                if (c.Value == '_' && !c.Box.IsEmpty && (previous is null || count == 0 || SameLine(previous.Value.Box, c.Box)))
                {
                    box = count == 0 ? c.Box : Union(box, c.Box);
                    count++;
                    previous = c;
                    continue;
                }

                if (count >= MinBlankLength)
                {
                    blanks.Add(box);
                }

                count = 0;
                previous = null;
                if (c.Value == '_' && !c.Box.IsEmpty)
                {
                    box = c.Box;
                    count = 1;
                    previous = c;
                }
            }

            if (count >= MinBlankLength)
            {
                blanks.Add(box);
            }

            return blanks;
        }

        /// <summary>The smallest rectangle that holds both.</summary>
        public static PdfRect Union(PdfRect a, PdfRect b) =>
            new(Math.Min(a.Left, b.Left), Math.Min(a.Bottom, b.Bottom), Math.Max(a.Right, b.Right), Math.Max(a.Top, b.Top));

        private static bool SameLine(PdfRect a, PdfRect b)
        {
            var overlap = Math.Min(a.Top, b.Top) - Math.Max(a.Bottom, b.Bottom);
            return overlap > -1;
        }

        /// <summary>Next to each other on one line: a gap wider than about half a letter starts a new word.</summary>
        private static bool SameWord(PdfRect a, PdfRect b)
        {
            var height = Math.Max(a.Height, b.Height);
            return SameLine(a, b) && b.Left - a.Right <= Math.Max(height * 0.5, 2) && b.Left > a.Left - height;
        }
    }
}
