using System.Runtime.InteropServices;
using System.Text;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Reads the strings PDFium returns through "call once for the length, again for the data" APIs.
    /// </summary>
    internal static class NativeText
    {
        /// <summary>
        /// Reads a UTF-16LE string. <paramref name="read"/> gets a buffer (or zero) and its length in bytes and
        /// returns the length needed, including the terminating null.
        /// </summary>
        public static string Utf16(Func<IntPtr, uint, uint> read)
        {
            var length = read(IntPtr.Zero, 0);
            if (length <= 2)
            {
                return string.Empty;
            }

            var buffer = Marshal.AllocHGlobal((int)length);
            try
            {
                read(buffer, length);
                return Marshal.PtrToStringUni(buffer, (int)(length / 2) - 1) ?? string.Empty;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        /// <summary>
        /// Reads a 7-bit ASCII string, such as a link URI.
        /// </summary>
        public static string Ascii(Func<IntPtr, uint, uint> read)
        {
            var length = read(IntPtr.Zero, 0);
            if (length <= 1)
            {
                return string.Empty;
            }

            var buffer = new byte[length];
            var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                read(handle.AddrOfPinnedObject(), length);
            }
            finally
            {
                handle.Free();
            }

            return Encoding.UTF8.GetString(buffer, 0, (int)length - 1);
        }
    }
}
