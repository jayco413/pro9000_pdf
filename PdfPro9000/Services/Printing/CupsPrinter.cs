using System.Diagnostics;
using System.Globalization;
using PdfPro9000.Documents;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Services.Printing
{
    /// <summary>
    /// Prints on Linux and macOS through CUPS, which prints PDF files directly: the document (with any form entries
    /// and without its password, which CUPS can't supply) goes to <c>lp</c> as a temporary file, laid out first by
    /// <see cref="PdfPrintImposer"/> when the options call for more than fitting each page to a sheet.
    /// </summary>
    public static class CupsPrinter
    {
        private const string DefaultPrefix = "system default destination:";

        // CUPS doesn't report hardware margins through lpoptions; a quarter inch suits almost every printer.
        private const double CupsMargin = 18;

        /// <summary>Lists the printers CUPS knows, with its default destination when one is set.</summary>
        public static async Task<PrinterList> GetPrintersAsync()
        {
            var names = await RunAsync("lpstat", "-e");
            var printers = names.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var defaultLine = (await RunAsync("lpstat", "-d")).Trim();
            var defaultPrinter = defaultLine.StartsWith(DefaultPrefix, StringComparison.Ordinal) ? defaultLine[DefaultPrefix.Length..].Trim() : null;
            return new PrinterList(printers, string.IsNullOrEmpty(defaultPrinter) ? null : defaultPrinter);
        }

        /// <summary>Sends the requested pages to the chosen printer with <c>lp</c>, removing the temporary file afterward.</summary>
        public static async Task PrintAsync(PdfDocumentSession session, PrintRequest request)
        {
            var options = request.Options;
            var bytes = await session.Document.SaveAsync(removeSecurity: true);
            var arguments = new List<string>
            {
                "-d", request.Printer,
                "-n", request.Copies.ToString(CultureInfo.InvariantCulture),
                "-t", session.DisplayName,
                "-o", "sides=" + Sides(options.Duplex),
            };
            if (options.Grayscale)
            {
                arguments.AddRange(new[] { "-o", "print-color-mode=monochrome" });
            }

            if (options.IsOnePageFitted)
            {
                // CUPS fits each page to the paper itself, so the document goes as it is with the pages to print.
                var pages = PageRangeParser.Format(request.Pages).Replace(" ", string.Empty, StringComparison.Ordinal);
                arguments.AddRange(new[] { "-o", "fit-to-page", "-o", "page-ranges=" + pages });
            }
            else
            {
                // Other layouts are laid out here, one PDF page per printed side, at the paper's own size.
                var paper = await GetPaperAsync(request.Printer);
                var plan = PrintLayoutPlanner.Plan(request.Pages.Select(index => session.Pages[index]).ToArray(), paper, options);
                bytes = await PdfPrintImposer.ImposeAsync(bytes, plan);
                arguments.AddRange(new[] { "-o", "print-scaling=none" });
            }

            var folder = Directory.CreateTempSubdirectory("PdfPro9000-print-");
            try
            {
                var file = Path.Combine(folder.FullName, "document.pdf");
                await File.WriteAllBytesAsync(file, bytes);

                // lp copies the file into the print queue before it returns, so the temporary copy can go right after.
                arguments.Add(file);
                await RunAsync("lp", arguments.ToArray());
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        private static string Sides(DuplexMode duplex) => duplex switch
        {
            DuplexMode.LongEdge => "two-sided-long-edge",
            DuplexMode.ShortEdge => "two-sided-short-edge",
            _ => "one-sided",
        };

        /// <summary>The printer's paper from its CUPS options, or Letter when they don't name a size.</summary>
        private static async Task<PrintPaper> GetPaperAsync(string printer)
        {
            var options = await RunAsync("lpoptions", "-p", printer);
            return MediaSizeParser.TryParse(options, out var width, out var height)
                ? PrintPaper.WithMargin(width, height, CupsMargin)
                : PrintPaper.Letter;
        }

        /// <summary>Runs a CUPS command (arguments passed as a list, never through a shell) and returns its output.</summary>
        private static async Task<string> RunAsync(string command, params string[] arguments)
        {
            var info = new ProcessStartInfo(command) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var argument in arguments)
            {
                info.ArgumentList.Add(argument);
            }

            using var process = Process.Start(info) ?? throw new InvalidOperationException($"Couldn't start {command}.");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            if (process.ExitCode != 0)
            {
                var message = (await error).Trim();
                throw new InvalidOperationException(message.Length > 0 ? message : $"{command} failed with exit code {process.ExitCode}.");
            }

            return await output;
        }
    }
}
