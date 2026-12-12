namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How hard to shrink a document: images showing more detail than <paramref name="TargetPpi"/> pixels per inch
    /// are scaled down to it and saved as JPEG at <paramref name="JpegQuality"/>.
    /// </summary>
    public sealed record ReduceSizeOptions(int TargetPpi = 150, int JpegQuality = 75)
    {
        /// <summary>Images may be this much sharper than the target before they are worth scaling down.</summary>
        public const double Tolerance = 1.25;

        /// <summary>Smallest file: 100 pixels per inch at JPEG quality 60.</summary>
        public static ReduceSizeOptions Smallest { get; } = new(100, 60);

        /// <summary>The default: 150 pixels per inch at JPEG quality 75.</summary>
        public static ReduceSizeOptions Balanced { get; } = new(150, 75);

        /// <summary>Sharper images, less saving: 200 pixels per inch at JPEG quality 85.</summary>
        public static ReduceSizeOptions BetterImages { get; } = new(200, 85);
    }
}
