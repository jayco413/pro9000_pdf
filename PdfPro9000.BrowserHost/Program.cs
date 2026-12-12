using PdfPro9000.Domain.Services;

namespace PdfPro9000.BrowserHost
{
    /// <summary>Entry point: answers the browser extension until the browser closes the connection.</summary>
    public static class Program
    {
        /// <summary>Exit code when the program is started by hand rather than by a browser.</summary>
        private const int NotStartedByBrowser = 2;

        /// <summary>Runs the host over standard input and output.</summary>
        public static async Task<int> Main(string[] args)
        {
            if (!BrowserHostNames.IsHostLaunch(args))
            {
                Console.Error.WriteLine("This program is started by the PDF Pro 9000 browser extension, not by hand.");
                return NotStartedByBrowser;
            }

            var downloads = DownloadFolder.ForCurrentUser();
            var session = new BrowserHostSession(downloads, AppLauncher.Open);
            await using var input = Console.OpenStandardInput();
            await using var output = Console.OpenStandardOutput();
            await session.RunAsync(input, output);
            return 0;
        }
    }
}
