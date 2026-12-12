using System.Text;
using System.Text.Json;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// The native messaging host's conversation with the browser extension. The extension either names a local file
    /// ("open-file" with a file: URL) or sends a PDF it fetched with the person's own browser session, in pieces
    /// ("begin", "chunk" with Base64 data, "end"), because the host can't sign in to the site itself. The host saves
    /// the PDF, checks it really is one, and asks the app to open it. Each request gets one reply: {"ok":true}, or
    /// {"ok":false,"error":"..."} with a message the extension shows as is.
    /// </summary>
    public sealed class BrowserHostSession
    {
        /// <summary>Largest PDF accepted from the browser.</summary>
        public const long MaxBytes = 512L * 1024 * 1024;

        /// <summary>Downloads older than this are removed when the host starts, so the folder doesn't grow forever.</summary>
        public static readonly TimeSpan KeepDownloads = TimeSpan.FromDays(7);

        private readonly string _downloadFolder;
        private readonly Action<string> _open;
        private BrowserTransfer? _transfer;

        /// <summary>
        /// Creates a session that saves downloads in <paramref name="downloadFolder"/> and opens files with
        /// <paramref name="open"/>, which throws <see cref="IOException"/> with a message for the person when it can't.
        /// </summary>
        public BrowserHostSession(string downloadFolder, Action<string> open)
        {
            _downloadFolder = downloadFolder;
            _open = open;
        }

        /// <summary>Answers messages until the browser closes the connection; a download cut off part way is deleted.</summary>
        public async Task RunAsync(Stream input, Stream output, CancellationToken cancellationToken = default)
        {
            RemoveOldDownloads(DateTime.UtcNow);
            try
            {
                while (await NativeMessaging.ReadAsync(input, cancellationToken) is { } message)
                {
                    var reply = Handle(message);
                    if (reply is not null)
                    {
                        await NativeMessaging.WriteAsync(output, reply, cancellationToken);
                    }
                }
            }
            finally
            {
                Abandon();
            }
        }

        /// <summary>Handles one message and returns the reply, or null when the message needs none (a chunk that went well).</summary>
        public string? Handle(string message)
        {
            try
            {
                using var document = JsonDocument.Parse(message);
                var root = document.RootElement;
                var type = root.ValueKind == JsonValueKind.Object ? Text(root, "type") : null;
                return type switch
                {
                    "open-file" => OpenFile(Text(root, "url")),
                    "begin" => Begin(Text(root, "name"), root.TryGetProperty("size", out var size) && size.ValueKind == JsonValueKind.Number && size.TryGetInt64(out var bytes) ? bytes : -1),
                    "chunk" => Chunk(Text(root, "data")),
                    "end" => End(),
                    _ => Failure("PDF Pro 9000 didn't understand the request. Update the browser extension and the app to the same version."),
                };
            }
            catch (JsonException)
            {
                Abandon();
                return Failure("PDF Pro 9000 didn't understand the request.");
            }
            catch (IOException ex)
            {
                Abandon();
                return Failure("The PDF couldn't be saved for opening: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Abandon();
                return Failure("The PDF couldn't be saved for opening: " + ex.Message);
            }
        }

        /// <summary>Deletes downloads older than <see cref="KeepDownloads"/>; files still open elsewhere are left for next time.</summary>
        public void RemoveOldDownloads(DateTime utcNow)
        {
            if (!Directory.Exists(_downloadFolder) || !DownloadFolder.IsSafe(_downloadFolder))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(_downloadFolder, "*.pdf"))
            {
                try
                {
                    if (utcNow - File.GetLastWriteTimeUtc(file) > KeepDownloads)
                    {
                        File.Delete(file);
                    }
                }
                catch (IOException)
                {
                    // Open in the app right now; it goes on a later run.
                }
                catch (UnauthorizedAccessException)
                {
                    // Not ours to delete after all; leave it.
                }
            }
        }

        private string OpenFile(string? url)
        {
            Abandon();
            // A file: URL with a host is a network share; even checking it exists would connect to that computer (and
            // can hand it the person's Windows credentials), so only plain local paths are opened.
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !uri.IsFile || uri.IsUnc || !string.IsNullOrEmpty(uri.Host))
            {
                return Failure("Only files on this computer can be opened directly.");
            }

            var path = uri.LocalPath;
            if (!File.Exists(path))
            {
                return Failure("The file couldn't be found on this computer.");
            }

            return Launch(path);
        }

        private string? Begin(string? name, long size)
        {
            Abandon();
            if (size > MaxBytes)
            {
                return Failure("The PDF is too large to open from the browser. Download it and open it from the file.");
            }

            if (!DownloadFolder.Prepare(_downloadFolder))
            {
                return Failure("The folder for PDFs from the browser isn't safe to use. Remove it and try again: " + _downloadFolder);
            }

            var fileName = DownloadNames.Unique(DownloadNames.Safe(name), candidate => File.Exists(Path.Combine(_downloadFolder, candidate)));
            var path = Path.Combine(_downloadFolder, fileName);
            _transfer = new BrowserTransfer(path, new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None));
            return null;
        }

        private string? Chunk(string? data)
        {
            if (_transfer is not { } transfer)
            {
                return Failure("The PDF arrived out of order. Try again.");
            }

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(data ?? string.Empty);
            }
            catch (FormatException)
            {
                Abandon();
                return Failure("The PDF arrived damaged. Try again.");
            }

            if (transfer.Length + bytes.Length > MaxBytes)
            {
                Abandon();
                return Failure("The PDF is too large to open from the browser. Download it and open it from the file.");
            }

            transfer.Append(bytes);
            return null;
        }

        private string End()
        {
            if (_transfer is not { } transfer)
            {
                return Failure("The PDF arrived out of order. Try again.");
            }

            if (!transfer.LooksLikePdf)
            {
                Abandon();
                return Failure("That isn't a PDF file. The site may have sent a web page instead, for example a sign-in page.");
            }

            transfer.Stream.Dispose();
            _transfer = null;
            return Launch(transfer.Path);
        }

        /// <summary>Asks the app to open the file; a failure to start it comes back with the launcher's own message.</summary>
        private string Launch(string path)
        {
            try
            {
                _open(path);
                return Success();
            }
            catch (IOException ex)
            {
                return Failure(ex.Message);
            }
        }

        /// <summary>Closes and deletes a download that didn't finish.</summary>
        private void Abandon()
        {
            if (_transfer is not { } transfer)
            {
                return;
            }

            _transfer = null;
            transfer.Stream.Dispose();
            try
            {
                File.Delete(transfer.Path);
            }
            catch (IOException)
            {
                // Removed with the old downloads on a later run.
            }
        }

        private static string? Text(JsonElement root, string property) =>
            root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        private static string Success() => "{\"ok\":true}";

        private static string Failure(string error)
        {
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                writer.WriteBoolean("ok", false);
                writer.WriteString("error", error);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(buffer.ToArray());
        }
    }
}
