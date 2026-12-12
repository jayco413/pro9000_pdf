using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Exceptions;
using OcrWord = PdfPro9000.Domain.Models.OcrWord;
using TessImage = TesseractOCR.Pix.Image;

namespace PdfPro9000.Platform.Ocr
{
    /// <summary>
    /// Recognizes text in rendered pages with Tesseract, which ships with the app (engine and English language data),
    /// so it works the same on every computer without any language packs installed.
    /// </summary>
    public sealed class OcrService : IDisposable
    {
        /// <summary>The largest image side sent to Tesseract, in pixels; larger pages are rendered at a lower scale.</summary>
        public const int MaxImageDimension = 6000;

        private readonly string _dataPath;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private Engine? _engine;
        private bool _disposed;

        /// <param name="dataPath">The folder holding <c>eng.traineddata</c>; by default the <c>tessdata</c> folder beside the app.</param>
        public OcrService(string? dataPath = null)
        {
            _dataPath = dataPath ?? Path.Combine(AppContext.BaseDirectory, "tessdata");
        }

        /// <summary>True when the English language data is installed beside the app.</summary>
        public bool IsAvailable => File.Exists(Path.Combine(_dataPath, "eng.traineddata"));

        /// <summary>
        /// Finds words in a rendered page. Runs on a background thread; one page at a time, as a Tesseract engine
        /// can't be shared between threads.
        /// </summary>
        /// <param name="page">The page rendered at <paramref name="pixelsPerPoint"/>.</param>
        /// <param name="pixelsPerPoint">The render scale, used to convert word boxes back to points.</param>
        /// <returns>Words with boxes on the displayed page, in points.</returns>
        public async Task<IReadOnlyList<OcrWord>> RecognizeAsync(RenderedPage page, double pixelsPerPoint)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            await _gate.WaitAsync();
            try
            {
                return await Task.Run(() => Recognize(page, pixelsPerPoint));
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Frees the Tesseract engine, waiting for a recognition in progress to finish first.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _gate.Wait();
            try
            {
                _engine?.Dispose();
                _engine = null;
            }
            finally
            {
                _gate.Release();
                _gate.Dispose();
            }
        }

        private IReadOnlyList<OcrWord> Recognize(RenderedPage page, double pixelsPerPoint)
        {
            if (!IsAvailable)
            {
                throw new PdfOperationException("The text recognition data is missing. Reinstall PDF Pro 9000 to restore it.");
            }

            try
            {
                _engine ??= new Engine(_dataPath, Language.English, EngineMode.Default);
                using var image = TessImage.LoadFromMemory(BmpEncoder.Encode(page));
                using var result = _engine.Process(image);
                var words = new List<OcrWord>();
                foreach (var block in result.Layout)
                {
                    foreach (var paragraph in block.Paragraphs)
                    {
                        foreach (var line in paragraph.TextLines)
                        {
                            foreach (var word in line.Words)
                            {
                                var text = word.Text?.Trim();
                                if (string.IsNullOrEmpty(text) || word.BoundingBox is not { } box)
                                {
                                    continue;
                                }

                                words.Add(new OcrWord(text, new ViewRect(box.X1 / pixelsPerPoint, box.Y1 / pixelsPerPoint, box.Width / pixelsPerPoint, box.Height / pixelsPerPoint)));
                            }
                        }
                    }
                }

                return words;
            }
            catch (DllNotFoundException ex)
            {
                _engine?.Dispose();
                _engine = null;
                throw new PdfOperationException(MissingLibraryMessage(ex.Message));
            }
            catch (Exception ex) when (ex is TesseractException or BadImageFormatException or IOException)
            {
                _engine?.Dispose();
                _engine = null;
                throw new PdfOperationException($"Text recognition failed: {ex.Message}");
            }
        }

        /// <summary>
        /// The message when the OCR engine can't load. On Linux the engine's image library uses system libraries the
        /// app can't ship (GIF, JPEG, PNG, TIFF, WebP); the loader names the missing one, so the person is told which
        /// to install.
        /// </summary>
        internal static string MissingLibraryMessage(string loaderMessage)
        {
            var match = System.Text.RegularExpressions.Regex.Match(loaderMessage, @"(lib[\w.+-]+\.so[.\d]*): cannot open");
            if (!match.Success)
            {
                return $"Text recognition failed: {loaderMessage}";
            }

            var library = match.Groups[1].Value;
            var hint = library.StartsWith("libgif.", StringComparison.Ordinal) ? " On Ubuntu or Debian it is in the libgif7 package." : string.Empty;
            return $"Text recognition needs the system library {library}, which isn't installed. Install it with your package manager, then try again.{hint}";
        }
    }
}
