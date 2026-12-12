using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>The page's words and measures, with the label searches.</summary>
    /// <param name="text">The page's characters, for checking that a box is empty.</param>
    /// <param name="words">The page's words with their boxes, for finding labels.</param>
    /// <param name="typical">The usual height of the page's text, which sets field heights and label distances.</param>
    /// <param name="ceilings">Lines and box bottoms: a field on a line stops below the next one up.</param>
    internal sealed class FormFieldPage(PageText text, IReadOnlyList<PlacedWord> words, double typical, IReadOnlyList<PdfRect> ceilings)
    {
        /// <summary>How tall a fill-in field is: room for one line of the page's usual text.</summary>
        public double FieldHeight { get; } = Math.Clamp(typical * 1.6, 12, 22);

        /// <summary>How far before a blank or line its label may end.</summary>
        public double LineLabelDistance { get; } = typical * FormFieldDetector.LineLabelGapInLetters;

        public bool HasTextInside(PdfRect box)
        {
            var inner = FormFieldDetector.Inset(box, 1);
            return text.Chars.Any(c => !char.IsWhiteSpace(c.Value) && !c.Box.IsEmpty
                && inner.Contains(new PdfPoint((c.Box.Left + c.Box.Right) / 2, (c.Box.Bottom + c.Box.Top) / 2)));
        }

        /// <summary>Text standing on the line across a quarter of it or more: an underline or a filled-in row.</summary>
        public bool TextSitsOn(PdfRect line)
        {
            var covered = words
                .Where(w => w.Box.Bottom >= line.Bottom - 2 && w.Box.Bottom <= line.Top + typical * 1.2 && FormFieldDetector.HorizontalOverlap(w.Box, line) > 0)
                .Sum(w => FormFieldDetector.HorizontalOverlap(w.Box, line));
            return covered > line.Width * 0.25;
        }

        /// <summary>
        /// The field box, lowered at the top so it doesn't cover text or cross a line above; null when too little
        /// room is left.
        /// </summary>
        public PdfRect? SpaceAbove(PdfRect field)
        {
            var top = field.Top;
            foreach (var word in words)
            {
                if (word.Box.Bottom > field.Bottom + 1 && word.Box.Bottom < top && FormFieldDetector.HorizontalOverlap(word.Box, field) > 1)
                {
                    top = word.Box.Bottom - 1;
                }
            }

            foreach (var line in ceilings)
            {
                if (line.Bottom > field.Bottom + 1 && line.Bottom < top && FormFieldDetector.HorizontalOverlap(line, field) > 1)
                {
                    top = line.Bottom - 0.5;
                }
            }

            return top - field.Bottom >= 8 ? new PdfRect(field.Left, field.Bottom, field.Right, top) : null;
        }

        /// <summary>Words on the field's line just left of it, read back to the start of the label.</summary>
        public string? LabelLeft(PdfRect field, double maxDistance)
        {
            var row = words
                .Where(w => OnRow(w.Box, field) && w.Box.Right <= field.Left + 2)
                .OrderByDescending(w => w.Box.Right)
                .ToList();
            if (row.Count == 0 || field.Left - row[0].Box.Right > maxDistance)
            {
                return null;
            }

            var label = new List<PlacedWord> { row[0] };
            foreach (var word in row.Skip(1))
            {
                if (label.Count >= FormFieldDetector.MaxLabelWords || label[^1].Box.Left - word.Box.Right > typical * 1.5 || word.Text.EndsWith(':'))
                {
                    break;
                }

                label.Add(word);
            }

            label.Reverse();
            return Join(label);
        }

        /// <summary>Words just right of a check box on its line, like "☐ I agree".</summary>
        public string? LabelRight(PdfRect field)
        {
            var row = words
                .Where(w => OnRow(w.Box, field) && w.Box.Left >= field.Right - 1)
                .OrderBy(w => w.Box.Left)
                .ToList();
            if (row.Count == 0 || row[0].Box.Left - field.Right > typical * 2.5)
            {
                return null;
            }

            var label = new List<PlacedWord> { row[0] };
            foreach (var word in row.Skip(1))
            {
                if (label.Count >= FormFieldDetector.MaxLabelWords || word.Box.Left - label[^1].Box.Right > typical * 1.5)
                {
                    break;
                }

                label.Add(word);
            }

            return Join(label);
        }

        /// <summary>The nearest line of words just above the field and over it.</summary>
        public string? LabelAbove(PdfRect field) => NearestLine(words
            .Where(w => w.Box.Bottom >= field.Top - 1 && w.Box.Bottom <= field.Top + typical * 2.2 && FormFieldDetector.HorizontalOverlap(w.Box, field) > 0)
            .ToList(), nearestFirst: w => w.Box.Bottom);

        /// <summary>The nearest line of words just under a line, like "Signature" printed beneath it.</summary>
        public string? LabelBelow(PdfRect line) => NearestLine(words
            .Where(w => w.Box.Top <= line.Bottom + 1 && w.Box.Top >= line.Bottom - typical * 1.8 && FormFieldDetector.HorizontalOverlap(w.Box, line) > 0)
            .ToList(), nearestFirst: w => -w.Box.Top);

        private bool OnRow(PdfRect word, PdfRect field)
        {
            var center = (word.Bottom + word.Top) / 2;
            return center >= field.Bottom - typical * 0.3 && center <= field.Top + typical * 0.3;
        }

        private string? NearestLine(List<PlacedWord> candidates, Func<PlacedWord, double> nearestFirst)
        {
            if (candidates.Count == 0)
            {
                return null;
            }

            var nearest = candidates.OrderBy(nearestFirst).First();
            var line = candidates
                .Where(w => Math.Abs(w.Box.Bottom - nearest.Box.Bottom) <= typical * 0.5)
                .OrderBy(w => w.Box.Left)
                .Take(FormFieldDetector.MaxLabelWords)
                .ToList();
            return Join(line);
        }

        private static string? Join(IReadOnlyList<PlacedWord> label)
        {
            var joined = string.Join(' ', label.Select(w => w.Text)).Trim();
            return joined.Length == 0 ? null : joined;
        }
    }
}
