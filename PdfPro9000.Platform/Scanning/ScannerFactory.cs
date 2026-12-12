namespace PdfPro9000.Platform.Scanning
{
    /// <summary>The scanner support for this operating system.</summary>
    public static class ScannerFactory
    {
        /// <summary>WIA on Windows; SANE's <c>scanimage</c> on Linux and other systems.</summary>
        public static IScanner Create() => OperatingSystem.IsWindows() ? new WiaScanner() : new SaneScanner();
    }
}
