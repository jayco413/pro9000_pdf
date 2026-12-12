using System.Globalization;
using System.Text;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Draws the appearances of text boxes, callouts, clouds and stamps as PDF content streams. Everything is drawn in
    /// page space (the box is the comment's rectangle), and text runs along the displayed page, so it reads upright on
    /// rotated pages too.
    /// </summary>
    public static class CommentAppearance
    {
        /// <summary>Space between a text box's border and its text, in points.</summary>
        public const double Padding = 4;

        /// <summary>Line height as a multiple of the font size.</summary>
        public const double LineSpacing = 1.2;

        /// <summary>The font size of a stamp's label before it is fitted to the stamp.</summary>
        public const double StampFontSize = 22;

        private const double ArrowLength = 9;

        /// <summary>
        /// A text box: optional background and border, and the text wrapped to the box.
        /// </summary>
        /// <param name="box">The box in page space.</param>
        /// <param name="rotation">The page's /Rotate in quarter turns, so the text reads upright as displayed.</param>
        /// <param name="text">The box's text; long lines wrap to its width.</param>
        /// <param name="style">Colors, border width and font size.</param>
        public static AppearanceStream TextBox(PdfRect box, int rotation, string text, TextBoxStyle style)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(style);
            var content = new StringBuilder();
            DrawFrame(content, box, style);
            DrawText(content, box, rotation, text, style);
            return new AppearanceStream(content.ToString(), box, Identity);
        }

        /// <summary>
        /// A callout: a text box with a line from its nearest edge to <paramref name="target"/>, ending in an arrow.
        /// </summary>
        /// <returns>The drawing, whose box (the annotation's /Rect) covers the text box, line and arrowhead, and the
        /// callout line's points from the target to the box (the annotation's /CL).</returns>
        public static (AppearanceStream Appearance, IReadOnlyList<PdfPoint> CalloutLine) Callout(PdfRect box, PdfPoint target, int rotation, string text, TextBoxStyle style)
        {
            ArgumentNullException.ThrowIfNull(style);
            var edge = NearestEdgePoint(box, target);
            var content = new StringBuilder();
            DrawFrame(content, box, style);
            var bounds = box;
            var line = new[] { target, edge };
            if (Distance(edge, target) > 0.5)
            {
                var color = style.BorderColor ?? style.TextColor;
                var width = Math.Max(0.5, style.BorderWidth);
                content.Append(CultureInfo.InvariantCulture, $"q {Color(color)} RG {F(width)} w 1 J 1 j\n");
                content.Append(CultureInfo.InvariantCulture, $"{F(edge.X)} {F(edge.Y)} m {F(target.X)} {F(target.Y)} l S\n");
                foreach (var stroke in ArrowGeometry.Head(edge, target, Math.Max(width, ArrowLength / 3)))
                {
                    content.Append(CultureInfo.InvariantCulture, $"{F(stroke[0].X)} {F(stroke[0].Y)} m");
                    foreach (var point in stroke.Skip(1))
                    {
                        content.Append(CultureInfo.InvariantCulture, $" {F(point.X)} {F(point.Y)} l");
                    }

                    content.Append(" S\n");
                }

                content.Append("Q\n");
                bounds = bounds.Union(new PdfRect(target.X, target.Y, target.X, target.Y).Inflate(ArrowLength + width));
            }

            DrawText(content, box, rotation, text, style);
            return (new AppearanceStream(content.ToString(), bounds, Identity), line);
        }

        /// <summary>
        /// A cloud: scallops bulging out around <paramref name="inner"/>.
        /// </summary>
        /// <returns>The drawing, whose box (the annotation's /Rect) covers the scallops and line width.</returns>
        public static AppearanceStream Cloud(PdfRect inner, MarkupColor color, double width)
        {
            var bulge = ScallopSize(width) / 2;
            var content = new StringBuilder();
            content.Append(CultureInfo.InvariantCulture, $"q {Color(color)} RG {F(width)} w 1 J 1 j\n");
            var corners = new[]
            {
                new PdfPoint(inner.Left, inner.Bottom), new PdfPoint(inner.Right, inner.Bottom),
                new PdfPoint(inner.Right, inner.Top), new PdfPoint(inner.Left, inner.Top),
            };
            content.Append(CultureInfo.InvariantCulture, $"{F(corners[0].X)} {F(corners[0].Y)} m\n");
            for (var side = 0; side < 4; side++)
            {
                var from = corners[side];
                var to = corners[(side + 1) % 4];
                var length = Distance(from, to);
                var count = Math.Max(1, (int)Math.Round(length / ScallopSize(width)));

                // Counterclockwise around the box, the outward normal is the edge direction turned clockwise.
                var dx = (to.X - from.X) / Math.Max(1e-9, length);
                var dy = (to.Y - from.Y) / Math.Max(1e-9, length);
                var nx = dy;
                var ny = -dx;
                var step = length / count;
                var lift = step * 2 / 3;
                for (var i = 0; i < count; i++)
                {
                    var a = new PdfPoint(from.X + (dx * step * i), from.Y + (dy * step * i));
                    var b = new PdfPoint(from.X + (dx * step * (i + 1)), from.Y + (dy * step * (i + 1)));
                    content.Append(CultureInfo.InvariantCulture,
                        $"{F(a.X + (nx * lift))} {F(a.Y + (ny * lift))} {F(b.X + (nx * lift))} {F(b.Y + (ny * lift))} {F(b.X)} {F(b.Y)} c\n");
                }
            }

            content.Append("h S Q\n");
            return new AppearanceStream(content.ToString(), inner.Inflate(bulge + width + 1), Identity);
        }

        /// <summary>How far a cloud's scallops reach beyond its box, plus the line width.</summary>
        public static double CloudMargin(double width) => (ScallopSize(width) / 2) + width + 1;

        /// <summary>
        /// A rubber stamp: a rounded double border with the stamp's label, and a smaller line under it (such as who
        /// stamped it and when).
        /// </summary>
        public static AppearanceStream Stamp(PdfRect box, int rotation, StampKind kind, string detail)
        {
            ArgumentNullException.ThrowIfNull(detail);
            var color = StampColor(kind);
            var frame = DisplayFrame(box, rotation);
            var content = new StringBuilder();
            content.Append(CultureInfo.InvariantCulture, $"q {Color(color)} RG {Color(color)} rg 2 w\n");
            RoundedRect(content, box.Inflate(-1.5), Math.Min(6, Math.Min(box.Width, box.Height) / 4));
            content.Append("S 0.75 w\n");
            RoundedRect(content, box.Inflate(-4.5), Math.Min(4, Math.Min(box.Width, box.Height) / 5));
            content.Append("S Q\n");

            var label = StampLabel(kind);
            var hasDetail = detail.Length > 0;
            var labelSize = FitFont(label, frame.Width - 14, (frame.Height - 10) * (hasDetail ? 0.62 : 1) / 0.75, StampFontSize * 2, bold: true);
            var detailSize = hasDetail ? FitFont(detail, frame.Width - 14, (frame.Height - 10) * 0.3 / 0.75, 9, bold: false) : 0;
            var labelBaseline = hasDetail ? (frame.Height * 0.55) + (labelSize * 0.36) : (frame.Height / 2) + (labelSize * 0.36);
            content.Append(CultureInfo.InvariantCulture, $"BT {Color(color)} rg\n");
            WriteLine(content, frame, "/HeBo", labelSize, (frame.Width - (HelveticaMetrics.Measure(label, labelSize) * BoldFactor)) / 2, labelBaseline, label);
            if (hasDetail)
            {
                WriteLine(content, frame, "/Helv", detailSize, (frame.Width - HelveticaMetrics.Measure(detail, detailSize)) / 2, frame.Height - 8, detail);
            }

            content.Append("ET\n");
            return new AppearanceStream(content.ToString(), box, Identity);
        }

        /// <summary>A stamp's displayed size in points (width, height), for placing it with a click.</summary>
        public static (double Width, double Height) StampSize(StampKind kind) =>
            (Math.Max(120, (HelveticaMetrics.Measure(StampLabel(kind), StampFontSize) * BoldFactor) + 30), 48);

        /// <summary>The stamp's text, as printed on it.</summary>
        public static string StampLabel(StampKind kind) => kind switch
        {
            StampKind.Approved => "APPROVED",
            StampKind.NotApproved => "NOT APPROVED",
            StampKind.Draft => "DRAFT",
            StampKind.Final => "FINAL",
            StampKind.Confidential => "CONFIDENTIAL",
            StampKind.ForComment => "FOR COMMENT",
            _ => kind.ToString().ToUpperInvariant(),
        };

        /// <summary>The standard /Name for the stamp (PDF 32000-1 table 181).</summary>
        public static string StampName(StampKind kind) => kind.ToString();

        /// <summary>Green for approval, red for refusal and restriction, blue for work in progress.</summary>
        public static MarkupColor StampColor(StampKind kind) => kind switch
        {
            StampKind.Approved or StampKind.Final => new MarkupColor(46, 125, 50),
            StampKind.NotApproved or StampKind.Confidential => new MarkupColor(198, 40, 40),
            _ => new MarkupColor(21, 101, 192),
        };

        /// <summary>
        /// The default appearance string (/DA) for a text box: its font, size and text color.
        /// </summary>
        public static string DefaultAppearance(TextBoxStyle style) =>
            string.Create(CultureInfo.InvariantCulture, $"/Helv {F(style.FontSize)} Tf {Color(style.TextColor)} rg");

        /// <summary>
        /// The point on <paramref name="box"/>'s edge nearest <paramref name="target"/>. A target inside the box is
        /// returned as it is.
        /// </summary>
        public static PdfPoint NearestEdgePoint(PdfRect box, PdfPoint target)
        {
            var x = Math.Clamp(target.X, box.Left, box.Right);
            var y = Math.Clamp(target.Y, box.Bottom, box.Top);
            return new PdfPoint(x, y);
        }

        /// <summary>The PDF string for <paramref name="text"/> in WinAnsiEncoding; characters it lacks become "?".</summary>
        public static string PdfString(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            var result = new StringBuilder("(");
            foreach (var c in text)
            {
                var code = WinAnsiText.TryGetCode(c, out var value) ? value : (byte)'?';
                if (code is (byte)'(' or (byte)')' or (byte)'\\')
                {
                    result.Append('\\').Append((char)code);
                }
                else if (code > 126)
                {
                    result.Append('\\').Append(Convert.ToString(code, 8).PadLeft(3, '0'));
                }
                else
                {
                    result.Append((char)code);
                }
            }

            return result.Append(')').ToString();
        }

        // Helvetica-Bold is a little wider than Helvetica; close enough to center and fit stamp labels.
        private const double BoldFactor = 1.08;

        private static readonly AffineMatrix Identity = new(1, 0, 0, 1, 0, 0);

        private static double ScallopSize(double width) => 12 + (2 * width);

        private static void DrawFrame(StringBuilder content, PdfRect box, TextBoxStyle style)
        {
            var inset = style.BorderColor is null ? 0 : style.BorderWidth / 2;
            var frame = box.Inflate(-inset);
            if (style.FillColor is { } fill)
            {
                content.Append(CultureInfo.InvariantCulture, $"q {Color(fill)} rg {F(box.Left)} {F(box.Bottom)} {F(box.Width)} {F(box.Height)} re f Q\n");
            }

            if (style.BorderColor is { } border && style.BorderWidth > 0)
            {
                content.Append(CultureInfo.InvariantCulture, $"q {Color(border)} RG {F(style.BorderWidth)} w {F(frame.Left)} {F(frame.Bottom)} {F(frame.Width)} {F(frame.Height)} re S Q\n");
            }
        }

        private static void DrawText(StringBuilder content, PdfRect box, int rotation, string text, TextBoxStyle style)
        {
            var frame = DisplayFrame(box, rotation);
            var size = Math.Max(1, style.FontSize);
            var inner = Padding + (style.BorderColor is null ? 0 : style.BorderWidth);
            var lines = TextWrapper.Wrap(text, Math.Max(1, frame.Width - (2 * inner)), line => HelveticaMetrics.Measure(line, size));

            // Clip to the box so text that doesn't fit is cut off instead of spilling over the page.
            content.Append(CultureInfo.InvariantCulture, $"q {F(box.Left)} {F(box.Bottom)} {F(box.Width)} {F(box.Height)} re W n\n");
            content.Append(CultureInfo.InvariantCulture, $"BT {Color(style.TextColor)} rg\n");
            for (var i = 0; i < lines.Count; i++)
            {
                var baseline = inner + (size * 0.9) + (i * size * LineSpacing);
                if (baseline - size > frame.Height)
                {
                    break;
                }

                if (lines[i].Length > 0)
                {
                    WriteLine(content, frame, "/Helv", size, inner, baseline, lines[i]);
                }
            }

            content.Append("ET Q\n");
        }

        /// <summary>
        /// Writes one line of text at (<paramref name="x"/>, <paramref name="baseline"/>), measured in points from the
        /// displayed box's top-left corner, y down.
        /// </summary>
        private static void WriteLine(StringBuilder content, DisplayBox frame, string font, double size, double x, double baseline, string text)
        {
            var origin = frame.ToPage(x, baseline);
            content.Append(CultureInfo.InvariantCulture,
                $"{font} {F(size)} Tf {F(frame.Right.X)} {F(frame.Right.Y)} {F(frame.Up.X)} {F(frame.Up.Y)} {F(origin.X)} {F(origin.Y)} Tm {PdfString(text)} Tj\n");
        }

        /// <summary>The largest font size up to <paramref name="max"/> at which <paramref name="text"/> fits.</summary>
        private static double FitFont(string text, double width, double height, double max, bool bold)
        {
            var natural = HelveticaMetrics.Measure(text, 1) * (bold ? BoldFactor : 1);
            var byWidth = natural > 0 ? width / natural : max;
            return Math.Max(4, Math.Min(max, Math.Min(byWidth, height)));
        }

        private static void RoundedRect(StringBuilder content, PdfRect r, double radius)
        {
            // 0.5523 places Bezier control points so each corner is a close quarter circle.
            var k = radius * 0.5523;
            content.Append(CultureInfo.InvariantCulture, $"{F(r.Left + radius)} {F(r.Bottom)} m {F(r.Right - radius)} {F(r.Bottom)} l ");
            content.Append(CultureInfo.InvariantCulture, $"{F(r.Right - radius + k)} {F(r.Bottom)} {F(r.Right)} {F(r.Bottom + radius - k)} {F(r.Right)} {F(r.Bottom + radius)} c ");
            content.Append(CultureInfo.InvariantCulture, $"{F(r.Right)} {F(r.Top - radius)} l ");
            content.Append(CultureInfo.InvariantCulture, $"{F(r.Right)} {F(r.Top - radius + k)} {F(r.Right - radius + k)} {F(r.Top)} {F(r.Right - radius)} {F(r.Top)} c ");
            content.Append(CultureInfo.InvariantCulture, $"{F(r.Left + radius)} {F(r.Top)} l ");
            content.Append(CultureInfo.InvariantCulture, $"{F(r.Left + radius - k)} {F(r.Top)} {F(r.Left)} {F(r.Top - radius + k)} {F(r.Left)} {F(r.Top - radius)} c ");
            content.Append(CultureInfo.InvariantCulture, $"{F(r.Left)} {F(r.Bottom + radius)} l ");
            content.Append(CultureInfo.InvariantCulture, $"{F(r.Left)} {F(r.Bottom + radius - k)} {F(r.Left + radius - k)} {F(r.Bottom)} {F(r.Left + radius)} {F(r.Bottom)} c h\n");
        }

        private static DisplayBox DisplayFrame(PdfRect box, int rotation)
        {
            // Treat the box as a little page with the page's rotation: PageTransform then gives its displayed corners.
            var info = new PageInfo(0, box.Left, box.Bottom, box.Width, box.Height, ((rotation % 4) + 4) % 4);
            var origin = PageTransform.DisplayToPdf(info, 0, 0);
            var alongX = PageTransform.DisplayToPdf(info, 1, 0);
            var alongY = PageTransform.DisplayToPdf(info, 0, 1);
            var right = new PdfPoint(alongX.X - origin.X, alongX.Y - origin.Y);
            var down = new PdfPoint(alongY.X - origin.X, alongY.Y - origin.Y);
            return new DisplayBox(origin, right, new PdfPoint(-down.X, -down.Y), info.DisplayWidth, info.DisplayHeight);
        }

        private static double Distance(PdfPoint a, PdfPoint b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

        private static string Color(MarkupColor color) =>
            string.Create(CultureInfo.InvariantCulture, $"{F(color.R / 255.0)} {F(color.G / 255.0)} {F(color.B / 255.0)}");

        private static string F(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
    }
}
