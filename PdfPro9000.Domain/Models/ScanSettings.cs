namespace PdfPro9000.Domain.Models
{
    /// <summary>How to scan a page: dots per inch and color.</summary>
    public sealed record ScanSettings(int Resolution = 200, ScanColorMode Mode = ScanColorMode.Color)
    {
        /// <summary>The resolutions offered in the scan window, in dots per inch.</summary>
        public static IReadOnlyList<int> Resolutions { get; } = new[] { 150, 200, 300, 600 };
    }
}
