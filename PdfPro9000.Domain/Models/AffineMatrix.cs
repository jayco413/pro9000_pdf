namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// A PDF transformation matrix [a b c d e f]: x' = a·x + c·y + e and y' = b·x + d·y + f.
    /// </summary>
    public readonly record struct AffineMatrix(double A, double B, double C, double D, double E, double F)
    {
        /// <summary>The matrix that leaves every point where it is.</summary>
        public static AffineMatrix Identity { get; } = new(1, 0, 0, 1, 0, 0);

        /// <summary>Maps <paramref name="point"/> through this matrix.</summary>
        public PdfPoint Apply(PdfPoint point) => new((A * point.X) + (C * point.Y) + E, (B * point.X) + (D * point.Y) + F);

        /// <summary>
        /// This matrix followed by <paramref name="then"/>, as PDF's <c>cm</c> operator combines a new matrix with the
        /// current one (<c>new × current</c>).
        /// </summary>
        public AffineMatrix Then(AffineMatrix then) => new(
            (A * then.A) + (B * then.C),
            (A * then.B) + (B * then.D),
            (C * then.A) + (D * then.C),
            (C * then.B) + (D * then.D),
            (E * then.A) + (F * then.C) + then.E,
            (E * then.B) + (F * then.D) + then.F);
    }
}
