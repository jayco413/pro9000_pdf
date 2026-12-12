using Avalonia.Controls;
using PdfPro9000.Dialogs;
using PdfPro9000.Documents;

namespace PdfPro9000.Services.Printing
{
    /// <summary>
    /// Asks what to print and sends it to the system's printing: Windows printing on Windows, CUPS elsewhere.
    /// </summary>
    public static class PrintService
    {
        /// <returns>False when the person canceled, or there was no printer to print on.</returns>
        public static async Task<bool> PrintAsync(PdfDocumentSession session, int currentPage, Window owner)
        {
            var printers = OperatingSystem.IsWindows() ? WindowsPrinter.GetPrinters() : await CupsPrinter.GetPrintersAsync();
            if (printers.Printers.Count == 0)
            {
                await MessageDialog.ShowAsync(owner, "No printers are set up on this computer. Add a printer in your system settings, then try again.", "Print", MessageButtons.Ok, MessageKind.Information);
                return false;
            }

            var request = await new PrintWindow(owner, printers, session.Pages.Count, currentPage).ShowAsync();
            if (request is null)
            {
                return false;
            }

            if (OperatingSystem.IsWindows())
            {
                await WindowsPrinter.PrintAsync(session, request);
            }
            else
            {
                await CupsPrinter.PrintAsync(session, request);
            }

            return true;
        }
    }
}
