using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Scanning
{
    /// <summary>Lists the computer's scanners and scans one page at a time.</summary>
    public interface IScanner
    {
        /// <summary>The scanners connected to this computer; empty when there are none.</summary>
        Task<IReadOnlyList<ScannerDevice>> ListAsync(CancellationToken cancellationToken = default);

        /// <summary>Scans one page from the device's glass or feeder.</summary>
        /// <exception cref="PdfOperationException">The scanner couldn't scan (busy, out of paper, disconnected).</exception>
        Task<PageImage> ScanAsync(ScannerDevice device, ScanSettings settings, CancellationToken cancellationToken = default);
    }
}
