namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Sizes a page thumbnail so its longer side fills a square, keeping the page's shape.
    /// </summary>
    public static class ThumbnailSizer
    {
        /// <returns>Pixel size, at least 1 by 1.</returns>
        public static (int Width, int Height) Fit(double pageWidth, double pageHeight, int maxSize)
        {
            maxSize = Math.Max(1, maxSize);
            if (pageWidth <= 0 || pageHeight <= 0 || double.IsNaN(pageWidth) || double.IsNaN(pageHeight))
            {
                return (maxSize, maxSize);
            }

            var scale = maxSize / Math.Max(pageWidth, pageHeight);
            return (Math.Clamp((int)Math.Round(pageWidth * scale), 1, maxSize), Math.Clamp((int)Math.Round(pageHeight * scale), 1, maxSize));
        }
    }
}
