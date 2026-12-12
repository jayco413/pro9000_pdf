using System.Runtime.InteropServices;

namespace PdfPro9000
{
    /// <summary>
    /// Shows a message before the UI framework is running: a system message box on Windows, standard error elsewhere.
    /// </summary>
    internal static partial class NativeMessage
    {
        private const uint IconWarning = 0x30;

        public static void Show(string text, string title)
        {
            if (OperatingSystem.IsWindows())
            {
                _ = MessageBoxW(IntPtr.Zero, text, title, IconWarning);
            }
            else
            {
                Console.Error.WriteLine(text);
            }
        }

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        private static partial int MessageBoxW(IntPtr owner, string text, string caption, uint type);
    }
}
