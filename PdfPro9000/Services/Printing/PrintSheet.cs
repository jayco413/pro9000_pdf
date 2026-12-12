using System.Runtime.Versioning;

namespace PdfPro9000.Services.Printing
{
    /// <summary>
    /// One printed side, rendered and waiting for the Windows printer. Empty for a blank side.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal sealed record PrintSheet(IReadOnlyList<PlacedImage> Images) : IDisposable
    {
        public void Dispose()
        {
            foreach (var image in Images)
            {
                image.Dispose();
            }
        }
    }
}
