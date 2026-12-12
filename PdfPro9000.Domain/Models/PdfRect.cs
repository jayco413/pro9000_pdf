namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A rectangle in PDF page space (points, y up). Always normalized: <see cref="Left"/> &lt;= <see cref="Right"/>
    /// and <see cref="Bottom"/> &lt;= <see cref="Top"/>.
    /// </summary>
    public readonly record struct PdfRect
    {
        /// <summary>Makes a rectangle from two opposite edges on each axis, in either order; the result is normalized.</summary>
        public PdfRect(double left, double bottom, double right, double top)
        {
            Left = Math.Min(left, right);
            Right = Math.Max(left, right);
            Bottom = Math.Min(bottom, top);
            Top = Math.Max(bottom, top);
        }

        /// <summary>The smallest x coordinate.</summary>
        public double Left { get; }

        /// <summary>The smallest y coordinate.</summary>
        public double Bottom { get; }

        /// <summary>The largest x coordinate.</summary>
        public double Right { get; }

        /// <summary>The largest y coordinate.</summary>
        public double Top { get; }

        /// <summary>Width in points.</summary>
        public double Width => Right - Left;

        /// <summary>Height in points.</summary>
        public double Height => Top - Bottom;

        /// <summary>True when the rectangle has no area.</summary>
        public bool IsEmpty => Width <= 0 || Height <= 0;

        /// <summary>The rectangle with <paramref name="a"/> and <paramref name="b"/> as opposite corners.</summary>
        public static PdfRect FromPoints(PdfPoint a, PdfPoint b) => new(a.X, a.Y, b.X, b.Y);

        /// <summary>True when <paramref name="point"/> is inside or on the edge.</summary>
        public bool Contains(PdfPoint point) => point.X >= Left && point.X <= Right && point.Y >= Bottom && point.Y <= Top;

        /// <summary>True when the two rectangles overlap with some area; touching edges don't count.</summary>
        public bool Intersects(PdfRect other) => other.Left < Right && other.Right > Left && other.Bottom < Top && other.Top > Bottom;

        /// <summary>The smallest rectangle that holds both.</summary>
        public PdfRect Union(PdfRect other) => new(Math.Min(Left, other.Left), Math.Min(Bottom, other.Bottom), Math.Max(Right, other.Right), Math.Max(Top, other.Top));

        /// <summary>The rectangle grown by <paramref name="amount"/> points on every side (shrunk when negative).</summary>
        public PdfRect Inflate(double amount) => new(Left - amount, Bottom - amount, Right + amount, Top + amount);
    }
}
