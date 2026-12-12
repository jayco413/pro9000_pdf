using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Decides the new pixel size of an image so it keeps the target detail at the largest size it is drawn.
    /// </summary>
    public static class ImageResamplePlanner
    {
        /// <summary>
        /// The new size, or null when the image is not sharp enough to be worth scaling down (or isn't drawn at all,
        /// when <paramref name="drawnWidth"/> is 0).
        /// </summary>
        /// <param name="pixelWidth">The image's width in pixels.</param>
        /// <param name="pixelHeight">The image's height in pixels.</param>
        /// <param name="drawnWidth">The largest width it is drawn at, in points.</param>
        /// <param name="drawnHeight">The largest height it is drawn at, in points.</param>
        /// <param name="options">The target detail.</param>
        public static (int Width, int Height)? Plan(int pixelWidth, int pixelHeight, double drawnWidth, double drawnHeight, ReduceSizeOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (pixelWidth < 1 || pixelHeight < 1 || drawnWidth <= 0 || drawnHeight <= 0)
            {
                return null;
            }

            var ppi = Math.Min(pixelWidth / (drawnWidth / 72), pixelHeight / (drawnHeight / 72));
            if (ppi <= options.TargetPpi * ReduceSizeOptions.Tolerance)
            {
                return null;
            }

            var scale = options.TargetPpi / ppi;
            return (Math.Max(1, (int)Math.Round(pixelWidth * scale)), Math.Max(1, (int)Math.Round(pixelHeight * scale)));
        }
    }
}
