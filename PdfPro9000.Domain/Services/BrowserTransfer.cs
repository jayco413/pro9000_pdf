namespace PdfPro9000.Domain.Services
{
    /// <summary>A PDF arriving from the browser extension, with its first bytes kept to check the PDF header at the end.</summary>
    internal sealed class BrowserTransfer
    {
        /// <summary>A PDF's "%PDF-" header must start within this many bytes.</summary>
        private const int HeaderWindow = 1024;

        private readonly MemoryStream _head = new();

        public BrowserTransfer(string path, FileStream stream)
        {
            Path = path;
            Stream = stream;
        }

        public string Path { get; }

        public FileStream Stream { get; }

        public long Length { get; private set; }

        public bool LooksLikePdf => _head.ToArray().AsSpan().IndexOf("%PDF-"u8) >= 0;

        public void Append(byte[] bytes)
        {
            Stream.Write(bytes);
            if (_head.Length < HeaderWindow)
            {
                _head.Write(bytes, 0, (int)Math.Min(bytes.Length, HeaderWindow - _head.Length));
            }

            Length += bytes.Length;
        }
    }
}
