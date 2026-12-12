namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Breaks text into lines that fit a width: at line breaks the text already has, then between words, and inside a
    /// word only when the word alone is too wide.
    /// </summary>
    public static class TextWrapper
    {
        /// <summary>The lines, in order. Each paragraph gives at least one line, so blank lines are kept.</summary>
        /// <param name="text">The text; any line break style.</param>
        /// <param name="maxWidth">The width lines must fit, in the units <paramref name="measure"/> returns.</param>
        /// <param name="measure">The width of a string.</param>
        public static IReadOnlyList<string> Wrap(string text, double maxWidth, Func<string, double> measure)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(measure);
            var lines = new List<string>();
            foreach (var paragraph in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
            {
                var line = string.Empty;
                foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    var candidate = line.Length == 0 ? word : line + " " + word;
                    if (measure(candidate) <= maxWidth)
                    {
                        line = candidate;
                        continue;
                    }

                    if (line.Length > 0)
                    {
                        lines.Add(line);
                    }

                    line = word;
                    while (line.Length > 1 && measure(line) > maxWidth)
                    {
                        var fit = FitPrefix(line, maxWidth, measure);
                        lines.Add(line[..fit]);
                        line = line[fit..];
                    }
                }

                lines.Add(line);
            }

            return lines;
        }

        /// <summary>The longest start of <paramref name="word"/> that fits, at least one character.</summary>
        private static int FitPrefix(string word, double maxWidth, Func<string, double> measure)
        {
            var count = 1;
            while (count < word.Length && measure(word[..(count + 1)]) <= maxWidth)
            {
                count++;
            }

            return count;
        }
    }
}
