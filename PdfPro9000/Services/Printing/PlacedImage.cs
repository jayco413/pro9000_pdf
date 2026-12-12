using System.Drawing;
using System.Runtime.Versioning;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Services.Printing
{
    /// <summary>
    /// A rendered page and where it goes on the sheet.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal sealed record PlacedImage(Bitmap Image, PrintPlacement Placement) : IDisposable
    {
        public void Dispose() => Image.Dispose();
    }
}
