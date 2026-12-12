using System.Globalization;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// The drawing for a new field's widget. Viewers redraw text and choice fields when their value changes, so those
    /// only need their border; check boxes and radio buttons need a drawing for each state.
    /// </summary>
    internal static class FormAppearance
    {
        /// <summary>ZapfDingbats check mark and filled circle, with their widths in thousandths of the font size.</summary>
        private const string Check = "4";
        private const double CheckWidth = 0.846;
        private const string Dot = "l";
        private const double DotWidth = 0.791;

        public static string Frame(double width, double height, bool border, bool round = false)
        {
            if (!border)
            {
                return string.Empty;
            }

            return round
                ? Circle(width, height, "1 g", "f") + Circle(width, height, "0.5 G 1 w", "S")
                : Invariant($"1 g 0 0 {width} {height} re f 0.5 G 1 w 0.5 0.5 {width - 1} {height - 1} re S\n");
        }

        /// <summary>The "on" drawing: the frame and a check mark (or a dot for a radio button).</summary>
        public static string On(double width, double height, bool border, bool radio)
        {
            var size = Math.Min(width, height) * (radio ? 0.5 : 0.8);
            var glyphWidth = (radio ? DotWidth : CheckWidth) * size;
            var x = (width - glyphWidth) / 2;
            var y = (height - (size * 0.7)) / 2;
            return Frame(width, height, border, radio) + Invariant($"0 g BT /ZaDb {size} Tf {x} {y} Td ({(radio ? Dot : Check)}) Tj ET\n");
        }

        /// <summary>An empty text area; the viewer draws the value.</summary>
        public const string EmptyText = "/Tx BMC EMC\n";

        /// <summary>An ellipse filling the box, drawn with four Bézier curves.</summary>
        private static string Circle(double width, double height, string style, string paint)
        {
            const double k = 0.5523;
            var rx = (width / 2) - 0.5;
            var ry = (height / 2) - 0.5;
            var cx = width / 2;
            var cy = height / 2;
            return Invariant($"{style} {cx + rx} {cy} m ")
                + Invariant($"{cx + rx} {cy + (k * ry)} {cx + (k * rx)} {cy + ry} {cx} {cy + ry} c ")
                + Invariant($"{cx - (k * rx)} {cy + ry} {cx - rx} {cy + (k * ry)} {cx - rx} {cy} c ")
                + Invariant($"{cx - rx} {cy - (k * ry)} {cx - (k * rx)} {cy - ry} {cx} {cy - ry} c ")
                + Invariant($"{cx + (k * rx)} {cy - ry} {cx + rx} {cy - (k * ry)} {cx + rx} {cy} c {paint}\n");
        }

        private static string Invariant(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
