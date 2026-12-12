using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Finds where a flat form expects input, the way a person would: blanks of underscores, lines with a label beside
    /// or under them, empty boxes, and small squares. Each field is named from its label and the fields come in
    /// reading order, which becomes the tab order.
    /// </summary>
    public static class FormFieldDetector
    {
        private const double DefaultTextHeight = 10;
        private const double MaxBoxLabelDistance = 120;

        /// <summary>A blank or line belongs to the label just before it: "Name: ____", not text across the page.</summary>
        internal const double LineLabelGapInLetters = 4;
        internal const int MaxLabelWords = 6;
        private static readonly HashSet<char> CheckBoxGlyphs = new() { '☐', '□', '❑', '❒', '▢', '❏', '❐' };

        /// <param name="text">The page's text.</param>
        /// <param name="geometry">The lines and boxes drawn on the page.</param>
        /// <param name="existingFields">Boxes of fields the page already has; nothing is added over them.</param>
        /// <param name="pageSize">The page's width and height, to ignore frames around the whole page.</param>
        public static IReadOnlyList<FormFieldSpec> Detect(PageText text, PageGeometry geometry, IReadOnlyList<PdfRect> existingFields, (double Width, double Height) pageSize)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(geometry);
            ArgumentNullException.ThrowIfNull(existingFields);
            var words = PageWords.Words(text);
            var ceilings = geometry.HorizontalLines.Concat(geometry.Boxes.Select(b => new PdfRect(b.Left, b.Bottom, b.Right, b.Bottom))).ToList();
            var page = new FormFieldPage(text, words, TypicalHeight(words), ceilings);
            var found = new List<(FormFieldSpec Field, string Label)>();

            void Add(FormFieldKind kind, PdfRect rect, string label)
            {
                if (rect.Width < 4 || rect.Height < 4 || existingFields.Any(e => Overlap(rect, e) > 0.3) || found.Any(f => Overlap(rect, f.Field.Rect) > 0.5))
                {
                    return;
                }

                found.Add((new FormFieldSpec(kind, string.Empty, text.PageIndex, rect) { Border = false }, label));
            }

            var pageArea = pageSize.Width * pageSize.Height;
            foreach (var c in text.Chars.Where(c => CheckBoxGlyphs.Contains(c.Value) && !c.Box.IsEmpty))
            {
                var side = Math.Max(c.Box.Width, c.Box.Height);
                var square = new PdfRect(c.Box.Left, c.Box.Bottom, c.Box.Left + side, c.Box.Bottom + side);
                Add(FormFieldKind.CheckBox, square, page.LabelRight(square) ?? page.LabelLeft(square, MaxBoxLabelDistance) ?? string.Empty);
            }

            // Inner boxes first, so a double outline gives one field.
            foreach (var box in geometry.Boxes.OrderBy(b => b.Width * b.Height))
            {
                if (box.Width * box.Height > pageArea * 0.25 || page.HasTextInside(box))
                {
                    continue;
                }

                var ratio = box.Width / box.Height;
                if (box.Width is >= 5 and <= 24 && box.Height is >= 5 and <= 24 && ratio is >= 0.75 and <= 1.33)
                {
                    Add(FormFieldKind.CheckBox, box, page.LabelRight(box) ?? page.LabelLeft(box, MaxBoxLabelDistance) ?? string.Empty);
                }
                else if (box.Width >= 30 && box.Height is >= 10 and <= 40)
                {
                    var inner = Inset(box, 1);
                    Add(FormFieldKind.Text, inner, page.LabelLeft(inner, MaxBoxLabelDistance) ?? page.LabelAbove(inner) ?? string.Empty);
                }
                else if (box.Width >= 60 && box.Height is > 40 and <= 400)
                {
                    var inner = Inset(box, 1);
                    Add(FormFieldKind.MultilineText, inner, page.LabelAbove(inner) ?? page.LabelLeft(inner, MaxBoxLabelDistance) ?? string.Empty);
                }
            }

            foreach (var blank in PageWords.Blanks(text))
            {
                var rect = page.SpaceAbove(new PdfRect(blank.Left, blank.Bottom, blank.Right, blank.Bottom + page.FieldHeight));
                if (rect is { } field)
                {
                    Add(FormFieldKind.Text, field, page.LabelLeft(field, page.LineLabelDistance) ?? page.LabelBelow(blank) ?? string.Empty);
                }
            }

            foreach (var line in geometry.HorizontalLines.Where(l => l.Width >= 30 && l.Height <= 3))
            {
                if (IsGridRule(line, geometry.VerticalLines) || page.TextSitsOn(line) || found.Any(f => f.Field.Rect.Bottom - 3 <= line.Top && f.Field.Rect.Bottom + 3 >= line.Bottom && HorizontalOverlap(f.Field.Rect, line) > 0.5 * line.Width))
                {
                    continue;
                }

                var candidate = page.SpaceAbove(new PdfRect(line.Left, line.Top + 0.5, line.Right, line.Top + 0.5 + page.FieldHeight));
                if (candidate is not { } field)
                {
                    continue;
                }

                // A line with nothing naming it is a divider, not a place to write. A caption under the line counts
                // only for a short line with nothing written just above it, as under a signature line: under a table
                // rule it is the next row, and under a header or footer rule it is running text.
                var captionable = field.Height >= page.FieldHeight - 0.01 && line.Width <= pageSize.Width * 0.6;
                var label = page.LabelLeft(field, page.LineLabelDistance) ?? (captionable ? page.LabelBelow(line) : null);
                if (label is not null)
                {
                    Add(FormFieldKind.Text, field, label);
                }
            }

            return Name(Order(found, page.FieldHeight));
        }

        /// <summary>A line that runs from one vertical line to another: a table's rule, not a place to write.</summary>
        private static bool IsGridRule(PdfRect line, IReadOnlyList<PdfRect> verticals)
        {
            bool Meets(double x) => verticals.Any(v => Math.Abs(((v.Left + v.Right) / 2) - x) <= 2 && v.Bottom <= line.Top + 2 && v.Top >= line.Bottom - 2);
            return Meets(line.Left) && Meets(line.Right);
        }

        /// <summary>The share of <paramref name="a"/>'s area that <paramref name="b"/> covers.</summary>
        public static double Overlap(PdfRect a, PdfRect b)
        {
            var width = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
            var height = Math.Min(a.Top, b.Top) - Math.Max(a.Bottom, b.Bottom);
            var area = a.Width * a.Height;
            return width <= 0 || height <= 0 || area <= 0 ? 0 : width * height / area;
        }

        internal static double HorizontalOverlap(PdfRect a, PdfRect b) => Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left));

        internal static PdfRect Inset(PdfRect rect, double by) => new(rect.Left + by, rect.Bottom + by, rect.Right - by, rect.Top - by);

        private static double TypicalHeight(IReadOnlyList<PlacedWord> words)
        {
            if (words.Count == 0)
            {
                return DefaultTextHeight;
            }

            var heights = words.Select(w => w.Box.Height).Where(h => h > 1).OrderBy(h => h).ToArray();
            return heights.Length == 0 ? DefaultTextHeight : Math.Clamp(heights[heights.Length / 2], 4, 30);
        }

        /// <summary>Top to bottom in rows, left to right within a row.</summary>
        private static IEnumerable<(FormFieldSpec Field, string Label)> Order(List<(FormFieldSpec Field, string Label)> found, double rowHeight)
        {
            var rows = new List<List<(FormFieldSpec Field, string Label)>>();
            foreach (var item in found.OrderByDescending(f => f.Field.Rect.Top))
            {
                var row = rows.LastOrDefault();
                if (row is not null && Math.Abs(row[0].Field.Rect.Top - item.Field.Rect.Top) <= rowHeight / 2)
                {
                    row.Add(item);
                }
                else
                {
                    rows.Add(new List<(FormFieldSpec, string)> { item });
                }
            }

            return rows.SelectMany(row => row.OrderBy(f => f.Field.Rect.Left));
        }

        private static IReadOnlyList<FormFieldSpec> Name(IEnumerable<(FormFieldSpec Field, string Label)> found)
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<FormFieldSpec>();
            foreach (var (field, label) in found)
            {
                var name = FormFieldNamer.FromLabel(label);
                name = FormFieldNamer.Unique(name.Length > 0 ? name : FormFieldNamer.Default(field.Kind), taken);
                taken.Add(name);
                result.Add(field with { Name = name });
            }

            return result;
        }
    }
}
