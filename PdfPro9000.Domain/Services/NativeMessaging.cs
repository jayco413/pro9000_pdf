using System.Buffers.Binary;
using System.Text;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Reads and writes browser native messages: a 32-bit length in the machine's byte order, then that many bytes of
    /// UTF-8 JSON. Chrome, Edge and Firefox all use this framing on standard input and output.
    /// </summary>
    public static class NativeMessaging
    {
        /// <summary>Largest message accepted from the browser; Chrome's own limit for messages to a host is 64 MiB.</summary>
        public const int MaxMessageBytes = 64 * 1024 * 1024;

        /// <summary>Reads the next message, or returns null when the browser has closed the connection.</summary>
        /// <exception cref="InvalidDataException">The message is cut off or larger than <see cref="MaxMessageBytes"/>.</exception>
        public static async Task<string?> ReadAsync(Stream input, CancellationToken cancellationToken = default)
        {
            var header = new byte[4];
            var read = await ReadFullyAsync(input, header, cancellationToken);
            if (read == 0)
            {
                return null;
            }

            if (read < header.Length)
            {
                throw new InvalidDataException("The message length was cut off.");
            }

            var length = BitConverter.IsLittleEndian ? BinaryPrimitives.ReadUInt32LittleEndian(header) : BinaryPrimitives.ReadUInt32BigEndian(header);
            if (length > MaxMessageBytes)
            {
                throw new InvalidDataException("The message is too large.");
            }

            var body = new byte[length];
            if (await ReadFullyAsync(input, body, cancellationToken) < body.Length)
            {
                throw new InvalidDataException("The message was cut off.");
            }

            return Encoding.UTF8.GetString(body);
        }

        /// <summary>Writes one message and flushes it, as the browser waits for whole messages.</summary>
        public static async Task WriteAsync(Stream output, string json, CancellationToken cancellationToken = default)
        {
            var body = Encoding.UTF8.GetBytes(json);
            var header = new byte[4];
            if (BitConverter.IsLittleEndian)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(header, (uint)body.Length);
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian(header, (uint)body.Length);
            }

            await output.WriteAsync(header, cancellationToken);
            await output.WriteAsync(body, cancellationToken);
            await output.FlushAsync(cancellationToken);
        }

        private static async Task<int> ReadFullyAsync(Stream input, byte[] buffer, CancellationToken cancellationToken)
        {
            var total = 0;
            while (total < buffer.Length)
            {
                var read = await input.ReadAsync(buffer.AsMemory(total), cancellationToken);
                if (read == 0)
                {
                    break;
                }

                total += read;
            }

            return total;
        }
    }
}
