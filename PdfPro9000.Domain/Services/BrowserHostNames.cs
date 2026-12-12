namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// The names that tie the browser extension to the native messaging host, and the check for whether a program was
    /// started by a browser as that host.
    /// </summary>
    public static class BrowserHostNames
    {
        /// <summary>The native messaging host name the extension connects to and the host manifests register.</summary>
        public const string HostName = "com.pdfpro9000.open";

        /// <summary>
        /// True when the arguments are the ones a browser passes to a native messaging host: Chrome and Edge pass the
        /// calling extension's origin first; Firefox passes the path of the host manifest and then the extension ID.
        /// </summary>
        public static bool IsHostLaunch(IReadOnlyList<string> args)
        {
            if (args.Count == 0)
            {
                return false;
            }

            if (args[0].StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Either separator: the manifest path is the browser's, in the form of the system it runs on.
            var manifest = args[0][(args[0].LastIndexOfAny(['/', '\\']) + 1)..];
            return args.Count >= 2
                && manifest.StartsWith(HostName, StringComparison.OrdinalIgnoreCase)
                && manifest.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
        }
    }
}
