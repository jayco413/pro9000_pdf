using System.IO.Pipes;
using System.Text;

namespace PdfPro9000.Platform.Process
{
    /// <summary>
    /// Keeps one running instance per user session. Later launches forward their arguments over a named pipe
    /// so files open as tabs in the window that is already running.
    /// </summary>
    public sealed class SingleInstanceChannel : IDisposable
    {
        private const int MaxMessageChars = 32 * 1024;
        private static readonly TimeSpan ErrorBackoff = TimeSpan.FromMilliseconds(500);
        private readonly string _pipeName;
        private readonly Mutex _mutex;
        private readonly CancellationTokenSource _cts = new();

        /// <summary>
        /// Claims the instance lock for this user's session, or finds that another instance already holds it.
        /// </summary>
        /// <param name="name">The app's name for its lock and pipe; the user name and session id are added to it.</param>
        public SingleInstanceChannel(string name)
        {
            var session = $"{Environment.UserName}.{System.Diagnostics.Process.GetCurrentProcess().SessionId}";
            _pipeName = $"{name}.{session}";
            _mutex = new Mutex(true, $@"Local\{name}.{session}", out var createdNew);
            IsPrimary = createdNew;
        }

        /// <summary>True when this is the first instance in the session, which should <see cref="Listen"/>; false when it should <see cref="TrySend"/> its arguments and exit.</summary>
        public bool IsPrimary { get; }

        /// <summary>
        /// Sends arguments to the primary instance. Returns false if it could not be reached.
        /// </summary>
        public bool TrySend(IReadOnlyList<string> args)
        {
            try
            {
                // CurrentUserOnly refuses a pipe owned by another account, so arguments never go to someone else's process.
                using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
                client.Connect(3000);
                var payload = Encoding.UTF8.GetBytes(string.Join('\0', args) + "\n");
                client.Write(payload);
                client.Flush();
                return true;
            }
            catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Starts listening for forwarded arguments. <paramref name="onArgs"/> runs on a background thread.
        /// </summary>
        public void Listen(Action<string[]> onArgs)
        {
            if (!IsPrimary)
            {
                throw new InvalidOperationException("Only the primary instance can listen for forwarded arguments.");
            }

            _ = Task.Run(async () =>
            {
                while (!_cts.IsCancellationRequested)
                {
                    try
                    {
                        await using var server = new NamedPipeServerStream(
                            _pipeName,
                            PipeDirection.In,
                            1,
                            PipeTransmissionMode.Byte,
                            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | PipeOptions.FirstPipeInstance);
                        await server.WaitForConnectionAsync(_cts.Token);
                        using var reader = new StreamReader(server, Encoding.UTF8);
                        var line = await ReadBoundedLineAsync(reader, _cts.Token);
                        onArgs(line.Length == 0 ? Array.Empty<string>() : line.Split('\0'));
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // A client that disconnects mid-message, or a pipe name already taken, must not spin the CPU.
                        try
                        {
                            await Task.Delay(ErrorBackoff, _cts.Token);
                        }
                        catch (OperationCanceledException)
                        {
                            return;
                        }
                    }
                }
            });
        }

        /// <summary>
        /// Reads one newline-terminated message, ignoring anything past <see cref="MaxMessageChars"/>.
        /// </summary>
        private static async Task<string> ReadBoundedLineAsync(StreamReader reader, CancellationToken cancellationToken)
        {
            var text = new StringBuilder();
            var buffer = new char[1024];
            while (text.Length < MaxMessageChars)
            {
                var read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken);
                if (read == 0)
                {
                    break;
                }

                var newline = Array.IndexOf(buffer, '\n', 0, read);
                text.Append(buffer, 0, newline >= 0 ? newline : read);
                if (newline >= 0)
                {
                    break;
                }
            }

            return text.Length > MaxMessageChars ? text.ToString(0, MaxMessageChars) : text.ToString();
        }

        /// <summary>Stops listening and, in the primary instance, releases the lock so a later launch can become primary.</summary>
        public void Dispose()
        {
            _cts.Cancel();
            if (IsPrimary)
            {
                _mutex.ReleaseMutex();
            }

            _mutex.Dispose();
            _cts.Dispose();
        }
    }
}
