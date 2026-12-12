using System.ComponentModel;
using System.Diagnostics;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Scanning
{
    /// <summary>
    /// Scans through SANE's <c>scanimage</c> command (the sane-utils package on Linux). Arguments are passed as a list,
    /// never through a shell.
    /// </summary>
    public sealed class SaneScanner : IScanner
    {
        private const string Command = "scanimage";

        /// <summary>The scanners SANE finds, from <c>scanimage</c>'s device list.</summary>
        /// <exception cref="PdfOperationException">SANE isn't installed, or <c>scanimage</c> failed.</exception>
        public async Task<IReadOnlyList<ScannerDevice>> ListAsync(CancellationToken cancellationToken = default)
        {
            var output = await RunAsync(SaneCommands.ListArguments(), cancellationToken);
            return SaneCommands.ParseDevices(System.Text.Encoding.UTF8.GetString(output));
        }

        /// <summary>Scans one page with <c>scanimage</c> as a PNG. Canceling stops the scan.</summary>
        /// <exception cref="PdfOperationException">SANE isn't installed, or the scanner reported an error.</exception>
        public async Task<PageImage> ScanAsync(ScannerDevice device, ScanSettings settings, CancellationToken cancellationToken = default)
        {
            var png = await RunAsync(SaneCommands.ScanArguments(device, settings), cancellationToken);
            return ScannedImage.Decode(png, settings.Resolution);
        }

        private static async Task<byte[]> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            var info = new ProcessStartInfo(Command) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var argument in arguments)
            {
                info.ArgumentList.Add(argument);
            }

            System.Diagnostics.Process process;
            try
            {
                process = System.Diagnostics.Process.Start(info) ?? throw new PdfOperationException("The scanner program couldn't be started.");
            }
            catch (Win32Exception)
            {
                throw new PdfOperationException("Scanning needs SANE. Install the sane-utils package (for example: sudo apt install sane-utils), then try again.");
            }

            using (process)
            {
                using var output = new MemoryStream();
                var copy = process.StandardOutput.BaseStream.CopyToAsync(output, cancellationToken);
                var error = process.StandardError.ReadToEndAsync(cancellationToken);
                try
                {
                    await process.WaitForExitAsync(cancellationToken);
                    await copy;
                }
                catch (OperationCanceledException)
                {
                    process.Kill(entireProcessTree: true);
                    throw;
                }

                if (process.ExitCode != 0)
                {
                    var message = (await error).Trim();
                    throw new PdfOperationException(message.Length > 0 ? $"The scanner reported: {message}" : "The scanner couldn't scan.");
                }

                return output.ToArray();
            }
        }
    }
}
