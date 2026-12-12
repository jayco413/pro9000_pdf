using System.Collections.Concurrent;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// Runs all PDFium work on one background thread. PDFium is not thread-safe, so every document, page and bitmap
    /// call goes through <see cref="InvokeAsync{T}(Func{T})"/>.
    /// </summary>
    public sealed class PdfiumThread : IDisposable
    {
        private static readonly Lazy<PdfiumThread> SharedInstance = new(() => new PdfiumThread());
        private readonly BlockingCollection<Action> _queue = new();
        private readonly Thread _thread;

        private PdfiumThread()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "PDFium" };
            _thread.Start();
        }

        /// <summary>The process-wide PDFium thread. PDFium has global state, so there is only ever one.</summary>
        public static PdfiumThread Shared => SharedInstance.Value;

        /// <summary>True when called from the PDFium thread itself.</summary>
        public bool IsCurrent => Thread.CurrentThread == _thread;

        /// <summary>
        /// Runs work on the PDFium thread, after anything already queued. Called from the PDFium thread itself, it runs
        /// the work straight away instead, so nested calls don't deadlock.
        /// </summary>
        /// <returns>The work's result, or its exception.</returns>
        public Task<T> InvokeAsync<T>(Func<T> work)
        {
            if (IsCurrent)
            {
                // Nested calls run inline; queueing them would deadlock the thread waiting on itself.
                try
                {
                    return Task.FromResult(work());
                }
                catch (Exception ex)
                {
                    return Task.FromException<T>(ex);
                }
            }

            var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _queue.Add(() =>
            {
                try
                {
                    completion.SetResult(work());
                }
                catch (Exception ex)
                {
                    completion.SetException(ex);
                }
            });
            return completion.Task;
        }

        /// <summary>Runs work that returns nothing on the PDFium thread, as <see cref="InvokeAsync{T}(Func{T})"/> does.</summary>
        public Task InvokeAsync(Action work) => InvokeAsync(() =>
        {
            work();
            return true;
        });

        private void Run()
        {
            // Version 2 starts V8, so forms can run their JavaScript (calculations, number formats, validation).
            PdfiumNative.FPDF_InitLibraryWithConfig(new LibraryConfig { Version = 2 });
            foreach (var work in _queue.GetConsumingEnumerable())
            {
                work();
            }
        }

        /// <summary>Stops accepting work; the thread finishes what is already queued and then ends.</summary>
        public void Dispose() => _queue.CompleteAdding();
    }
}
