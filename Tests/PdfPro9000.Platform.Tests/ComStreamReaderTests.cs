using System.Runtime.InteropServices;
using PdfPro9000.ShellExtension;

namespace PdfPro9000.Platform.Tests
{
    /// <summary>Reads real COM streams, as Explorer hands them to the thumbnail handler.</summary>
    public class ComStreamReaderTests
    {
        [Fact]
        public void AStream_IsReadWhole_AtItsOwnSize()
        {
            var data = Enumerable.Range(0, 3_000_000).Select(i => (byte)(i * 31)).ToArray();
            var stream = SHCreateMemStream(data, (uint)data.Length);
            try
            {
                Assert.Equal(data, ComStreamReader.ReadAll(stream));
            }
            finally
            {
                Marshal.Release(stream);
            }
        }

        [Fact]
        public void AStreamOverTheLimit_IsRefusedBeforeReading()
        {
            var data = new byte[ComStreamReader.MaxBytes + 1];
            var stream = SHCreateMemStream(data, (uint)data.Length);
            try
            {
                Assert.Null(ComStreamReader.ReadAll(stream));
            }
            finally
            {
                Marshal.Release(stream);
            }
        }

        [DllImport("shlwapi.dll")]
        private static extern IntPtr SHCreateMemStream(byte[] data, uint size);
    }
}
