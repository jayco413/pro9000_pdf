using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// A short-lived PDFium document used while merging or inserting pages. Must be created and disposed on the
    /// PDFium thread.
    /// </summary>
    internal sealed class NativeDocument : IDisposable
    {
        private IntPtr _data;

        private NativeDocument(IntPtr handle, IntPtr data)
        {
            Handle = handle;
            _data = data;
        }

        public IntPtr Handle { get; private set; }

        public int PageCount => PdfiumNative.FPDF_GetPageCount(Handle);

        public static NativeDocument Load(byte[] bytes, string? password)
        {
            var data = Marshal.AllocHGlobal(Math.Max(1, bytes.Length));
            Marshal.Copy(bytes, 0, data, bytes.Length);
            var handle = PdfiumNative.FPDF_LoadMemDocument64(data, (nuint)bytes.Length, password);
            if (handle == IntPtr.Zero)
            {
                var error = PdfiumNative.FPDF_GetLastError();
                Marshal.FreeHGlobal(data);
                if (error == PdfiumNative.ErrorPassword)
                {
                    throw new PdfPasswordException(!string.IsNullOrEmpty(password));
                }

                throw new PdfOperationException("One of the files isn't a PDF, or it is damaged.");
            }

            return new NativeDocument(handle, data);
        }

        public static NativeDocument CreateEmpty()
        {
            var handle = PdfiumNative.FPDF_CreateNewDocument();
            if (handle == IntPtr.Zero)
            {
                throw new PdfOperationException("A new document couldn't be created.");
            }

            return new NativeDocument(handle, IntPtr.Zero);
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                PdfiumNative.FPDF_CloseDocument(Handle);
                Handle = IntPtr.Zero;
            }

            if (_data != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_data);
                _data = IntPtr.Zero;
            }
        }
    }
}
