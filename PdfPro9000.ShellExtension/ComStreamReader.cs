namespace PdfPro9000.ShellExtension
{
    /// <summary>
    /// Reads a whole COM IStream through its vtable (ISequentialStream::Read is slot 3, IStream::Stat slot 12), without
    /// declaring the full IStream interface.
    /// </summary>
    internal static class ComStreamReader
    {
        /// <summary>
        /// Largest file the extension will read for a thumbnail. It runs inside Explorer's thumbnail process, so the
        /// file is read once into an array of its own size rather than a growing buffer.
        /// </summary>
        public const int MaxBytes = 256 * 1024 * 1024;

        /// <summary>STATSTG is 80 bytes on x64; its cbSize field is at offset 16.</summary>
        private const int StatSize = 80;

        private const int StatSizeOffset = 16;

        /// <summary>STATFLAG_NONAME: don't allocate the name, so nothing has to be freed.</summary>
        private const uint StatNoName = 1;

        /// <returns>The bytes, or null when reading failed or the file is larger than <see cref="MaxBytes"/>.</returns>
        public static unsafe byte[]? ReadAll(IntPtr stream)
        {
            if (stream == IntPtr.Zero)
            {
                return null;
            }

            var size = SizeOf(stream);
            if (size > MaxBytes)
            {
                return null;
            }

            return size >= 0 ? ReadExactly(stream, (int)size) : ReadChunks(stream);
        }

        /// <summary>The stream's size, or -1 when it can't say.</summary>
        private static unsafe long SizeOf(IntPtr stream)
        {
            var stat = (delegate* unmanaged[Stdcall]<IntPtr, byte*, uint, int>)(*(*(void***)stream + 12));
            var buffer = stackalloc byte[StatSize];
            new Span<byte>(buffer, StatSize).Clear();
            return stat(stream, buffer, StatNoName) < 0 ? -1 : (long)*(ulong*)(buffer + StatSizeOffset);
        }

        private static unsafe byte[]? ReadExactly(IntPtr stream, int size)
        {
            var read = (delegate* unmanaged[Stdcall]<IntPtr, byte*, uint, uint*, int>)(*(*(void***)stream + 3));
            var bytes = new byte[size];
            var total = 0;
            while (total < size)
            {
                uint count;
                int result;
                fixed (byte* buffer = &bytes[total])
                {
                    result = read(stream, buffer, (uint)(size - total), &count);
                }

                if (result < 0)
                {
                    return null;
                }

                total += (int)count;
                if (count == 0 || result == HResults.False)
                {
                    break;
                }
            }

            return total == size ? bytes : bytes[..total];
        }

        private static unsafe byte[]? ReadChunks(IntPtr stream)
        {
            var read = (delegate* unmanaged[Stdcall]<IntPtr, byte*, uint, uint*, int>)(*(*(void***)stream + 3));
            using var memory = new MemoryStream();
            var chunk = new byte[1024 * 1024];
            while (true)
            {
                uint count;
                int result;
                fixed (byte* buffer = chunk)
                {
                    result = read(stream, buffer, (uint)chunk.Length, &count);
                }

                if (result < 0)
                {
                    return null;
                }

                memory.Write(chunk, 0, (int)count);
                if (memory.Length > MaxBytes)
                {
                    return null;
                }

                if (count == 0 || result == HResults.False)
                {
                    return memory.ToArray();
                }
            }
        }
    }
}
