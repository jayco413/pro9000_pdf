using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Collects the bytes PDFium writes during FPDF_SaveAsCopy. PDFium calls back with a pointer to the
    /// FPDF_FILEWRITE struct; a GC handle stored right after the struct leads back to this object.
    /// </summary>
    internal sealed unsafe class PdfFileWriter
    {
        // PDFium writes in small blocks. Collecting them in fixed chunks and copying once into an array of the exact
        // size peaks at about twice the file size; a growing MemoryStream doubles its buffer and then copies it again
        // for ToArray, peaking near four times, which is over a gigabyte for a 300 MB scanned book.
        private const int ChunkSize = 4 * 1024 * 1024;
        private readonly List<byte[]> _chunks = new();
        private int _used = ChunkSize;
        private long _length;

        /// <summary>
        /// Saves <paramref name="document"/> and returns its bytes.
        /// </summary>
        public static byte[] Save(IntPtr document, uint flags)
        {
            var writer = new PdfFileWriter();
            var handle = GCHandle.Alloc(writer);
            var block = (FileWrite*)NativeMemory.AllocZeroed((nuint)sizeof(FileWrite));
            try
            {
                block->Version = 1;
                block->WriteBlock = &WriteBlock;
                block->Owner = GCHandle.ToIntPtr(handle);
                if (PdfiumNative.FPDF_SaveAsCopy(document, (IntPtr)block, flags) == 0)
                {
                    throw new PdfOperationException("The document couldn't be saved.");
                }

                return writer.ToArray();
            }
            finally
            {
                NativeMemory.Free(block);
                handle.Free();
            }
        }

        private void Append(ReadOnlySpan<byte> data)
        {
            while (!data.IsEmpty)
            {
                if (_used == ChunkSize)
                {
                    _chunks.Add(GC.AllocateUninitializedArray<byte>(ChunkSize));
                    _used = 0;
                }

                var count = Math.Min(data.Length, ChunkSize - _used);
                data[..count].CopyTo(_chunks[^1].AsSpan(_used));
                _used += count;
                _length += count;
                data = data[count..];
            }
        }

        private byte[] ToArray()
        {
            var result = GC.AllocateUninitializedArray<byte>(checked((int)_length));
            var offset = 0;
            foreach (var chunk in _chunks)
            {
                var count = (int)Math.Min(ChunkSize, _length - offset);
                chunk.AsSpan(0, count).CopyTo(result.AsSpan(offset));
                offset += count;
            }

            _chunks.Clear();
            return result;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static int WriteBlock(FileWrite* self, byte* data, CULong size)
        {
            try
            {
                var writer = (PdfFileWriter)GCHandle.FromIntPtr(self->Owner).Target!;
                writer.Append(new ReadOnlySpan<byte>(data, checked((int)size.Value)));
                return 1;
            }
            catch (Exception)
            {
                // Exceptions must not cross into native code; returning 0 makes PDFium abort the save.
                return 0;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FileWrite
        {
            public int Version;
            public delegate* unmanaged[Cdecl]<FileWrite*, byte*, CULong, int> WriteBlock;

            // Not part of FPDF_FILEWRITE: PDFium only reads the two fields above.
            public IntPtr Owner;
        }
    }
}
