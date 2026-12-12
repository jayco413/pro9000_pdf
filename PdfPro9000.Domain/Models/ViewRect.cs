namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A rectangle in view space (device-independent units, y down).
    /// </summary>
    public readonly record struct ViewRect(double X, double Y, double Width, double Height)
    {
        /// <summary>The right edge.</summary>
        public double Right => X + Width;

        /// <summary>The bottom edge (y grows downward).</summary>
        public double Bottom => Y + Height;

        /// <summary>The rectangle with <paramref name="a"/> and <paramref name="b"/> as opposite corners, in either order.</summary>
        public static ViewRect FromPoints(ViewPoint a, ViewPoint b) =>
            new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

        /// <summary>True when the two rectangles overlap with some area; touching edges don't count.</summary>
        public bool Intersects(ViewRect other) => other.X < Right && other.Right > X && other.Y < Bottom && other.Bottom > Y;

        /// <summary>True when <paramref name="point"/> is inside or on the edge.</summary>
        public bool Contains(ViewPoint point) => point.X >= X && point.X <= Right && point.Y >= Y && point.Y <= Bottom;
    }
}
