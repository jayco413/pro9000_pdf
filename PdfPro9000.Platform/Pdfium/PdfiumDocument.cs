using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Platform.Pdfium
{
    /// <summary>
    /// An open PDF held in PDFium, with interactive form filling. All work runs on the shared PDFium thread;
    /// the async methods can be called from any thread. Editing classes (<see cref="PdfPageEditor"/>,
    /// <see cref="PdfAnnotationEditor"/>, <see cref="PdfContentWriter"/>) work through the internal members.
    /// </summary>
    public sealed class PdfiumDocument : IAsyncDisposable
    {
        private const int VirtualKeyBack = 0x08;
        private const int VirtualKeyReturn = 0x0D;

        // Offset of FFI_OnChange in FPDF_FORMFILLINFO on x64: the int version (padded to 8) and seven callback pointers.
        private const int OnChangeOffset = 64;
        private const int JsPlatformOffset = 128;
        private const int JsPlatformSize = 128;
        private const int JsPlatformVersion = 3;

        /// <summary>Most pages kept loaded at once; enough for the pages on screen in two-page view plus neighbors.</summary>
        private const int MaxLoadedPages = 8;
        private static readonly ConcurrentDictionary<IntPtr, PdfiumDocument> FormOwners = new();
        private int _formChanged;
        private readonly Dictionary<int, LinkedListNode<(int Index, IntPtr Page)>> _pages = new();
        private readonly LinkedList<(int Index, IntPtr Page)> _pageOrder = new();
        private int _formPage = -1;
        private IntPtr _document;
        private IntPtr _data;
        private IntPtr _form;
        private IntPtr _formInfo;
        private IntPtr _jsPlatform;
        private string? _password;

        private PdfiumDocument(PdfiumThread thread)
        {
            Thread = thread;
        }

        /// <summary>Number of pages, refreshed after every change.</summary>
        public int PageCount { get; private set; }

        /// <summary>True when the document has interactive form fields (AcroForm).</summary>
        public bool HasForm { get; private set; }

        /// <summary>True when the document was opened from an encrypted file.</summary>
        public bool IsEncrypted { get; private set; }

        internal PdfiumThread Thread { get; }

        internal IntPtr Handle => _document;

        internal IntPtr Form => _form;

        /// <summary>
        /// Opens a PDF from its bytes.
        /// </summary>
        /// <exception cref="PdfPasswordException">The document needs a password, or the one given is wrong.</exception>
        /// <exception cref="PdfOperationException">The data isn't a PDF PDFium can read.</exception>
        public static async Task<PdfiumDocument> OpenAsync(byte[] bytes, string? password = null, PdfiumThread? thread = null)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            var document = new PdfiumDocument(thread ?? PdfiumThread.Shared);
            await document.Thread.InvokeAsync(() => document.Load(bytes, password));
            return document;
        }

        /// <summary>
        /// Opens a PDF file. The file is read straight into the memory PDFium reads from, so a large file is held
        /// once rather than also as a managed copy.
        /// </summary>
        public static async Task<PdfiumDocument> OpenFileAsync(string path, string? password = null, PdfiumThread? thread = null)
        {
            ArgumentNullException.ThrowIfNull(path);
            var (data, length) = await Task.Run(() => ReadToNative(path));
            var document = new PdfiumDocument(thread ?? PdfiumThread.Shared);
            await document.Thread.InvokeAsync(() => document.LoadNative(data, length, password));
            return document;
        }

        /// <summary>
        /// Replaces the open document with other bytes of the same document, such as an undo snapshot.
        /// The password used to open the document is reused.
        /// </summary>
        public Task ReloadAsync(byte[] bytes) => ReloadAsync(bytes, _password);

        /// <summary>
        /// Replaces the open document with new bytes that need a different password, such as after protecting it.
        /// </summary>
        public Task ReloadAsync(byte[] bytes, string? password) => Thread.InvokeAsync(() =>
        {
            CloseNative();
            Load(bytes, password);
        });

        /// <summary>True when the document holds digital signatures, which saving must keep valid.</summary>
        public bool IsSigned { get; private set; }

        private bool _fullSave;

        /// <summary>
        /// Fonts embedded for edits, by the installed font's data. Each one is about a megabyte, so it is embedded once
        /// per document and kept open until the document closes or reloads.
        /// </summary>
        private readonly Dictionary<byte[], IntPtr> _embeddedFonts = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Makes saves rewrite the whole file until the document is reloaded, even when it is signed, so content removed
        /// on purpose (redaction) doesn't stay behind in an earlier revision.
        /// </summary>
        public void RequireFullSave() => _fullSave = true;

        /// <summary>
        /// Saves the document. Typing in a focused form field is committed first. A signed document is saved
        /// incrementally (its original bytes, then the changes), because rewriting it would break its signatures.
        /// </summary>
        /// <param name="removeSecurity">Write the file without encryption (the document must have been opened with its password).</param>
        public Task<byte[]> SaveAsync(bool removeSecurity = false) => Thread.InvokeAsync(() =>
        {
            if (_form != IntPtr.Zero)
            {
                PdfiumNative.FORM_ForceToKillFocus(_form);
            }

            var flags = removeSecurity ? PdfiumNative.SaveRemoveSecurity : IsSigned && !_fullSave ? PdfiumNative.SaveIncremental : PdfiumNative.SaveNoIncremental;
            return PdfFileWriter.Save(_document, flags);
        });

        /// <summary>Every page's box and rotation, in page order.</summary>
        public Task<IReadOnlyList<PageInfo>> GetPagesAsync() => Thread.InvokeAsync<IReadOnlyList<PageInfo>>(() =>
            Enumerable.Range(0, PageCount).Select(GetPageInfo).ToArray());

        /// <summary>
        /// Renders part of a page to BGRA pixels.
        /// </summary>
        /// <param name="pageIndex">Zero-based page.</param>
        /// <param name="pixelsPerPoint">Scale: pixels per PDF point.</param>
        /// <param name="region">Part of the full page to render, in pixels at that scale.</param>
        /// <param name="options">Forms and print settings.</param>
        public Task<RenderedPage> RenderAsync(int pageIndex, double pixelsPerPoint, PixelRegion region, RenderOptions options) =>
            Thread.InvokeAsync(() => Render(pageIndex, pixelsPerPoint, region, options));

        /// <summary>
        /// The full-page pixel size at a scale, matching what <see cref="RenderAsync"/> uses.
        /// </summary>
        public static (int Width, int Height) PixelSize(PageInfo page, double pixelsPerPoint) =>
            (Math.Max(1, (int)Math.Round(page.DisplayWidth * pixelsPerPoint)), Math.Max(1, (int)Math.Round(page.DisplayHeight * pixelsPerPoint)));

        /// <summary>
        /// Sends a mouse event to the form fields on a page. Returns true when a field handled it.
        /// </summary>
        public Task<bool> FormMouseAsync(int pageIndex, FormMouseAction action, PdfPoint point, FormKeyModifiers modifiers) => Thread.InvokeAsync(() =>
        {
            if (_form == IntPtr.Zero)
            {
                return false;
            }

            var page = GetPage(pageIndex);
            _formPage = pageIndex;
            var flags = (int)modifiers;
            return action switch
            {
                FormMouseAction.Down => PdfiumNative.FORM_OnLButtonDown(_form, page, flags, point.X, point.Y) != 0,
                FormMouseAction.Up => PdfiumNative.FORM_OnLButtonUp(_form, page, flags, point.X, point.Y) != 0,
                FormMouseAction.DoubleClick => PdfiumNative.FORM_OnLButtonDoubleClick(_form, page, flags, point.X, point.Y) != 0,
                _ => PdfiumNative.FORM_OnMouseMove(_form, page, flags, point.X, point.Y) != 0,
            };
        });

        /// <summary>
        /// Sends a key press (a Windows virtual-key code) to the focused form field.
        /// </summary>
        public Task<bool> FormKeyAsync(int pageIndex, int virtualKey, FormKeyModifiers modifiers) => Thread.InvokeAsync(() =>
        {
            if (_form == IntPtr.Zero)
            {
                return false;
            }

            var page = GetPage(pageIndex);
            _formPage = pageIndex;
            var handled = PdfiumNative.FORM_OnKeyDown(_form, page, virtualKey, (int)modifiers) != 0;
            // PDFium edits text for Backspace and Enter in its character handler, as Windows sends them as WM_CHAR.
            // Callers must therefore drop control characters from the text they pass to FormTextAsync.
            if (virtualKey is VirtualKeyBack or VirtualKeyReturn)
            {
                handled |= PdfiumNative.FORM_OnChar(_form, page, virtualKey, (int)modifiers) != 0;
            }

            PdfiumNative.FORM_OnKeyUp(_form, page, virtualKey, (int)modifiers);
            return handled;
        });

        /// <summary>
        /// Types characters into the focused form field.
        /// </summary>
        public Task<bool> FormTextAsync(int pageIndex, string text, FormKeyModifiers modifiers) => Thread.InvokeAsync(() =>
        {
            if (_form == IntPtr.Zero)
            {
                return false;
            }

            var page = GetPage(pageIndex);
            _formPage = pageIndex;
            var handled = false;
            foreach (var c in text.Where(c => !char.IsControl(c)))
            {
                handled |= PdfiumNative.FORM_OnChar(_form, page, c, (int)modifiers) != 0;
            }

            return handled;
        });

        /// <summary>
        /// Commits and leaves the focused form field, if any.
        /// </summary>
        public Task FormKillFocusAsync() => Thread.InvokeAsync(() =>
        {
            if (_form != IntPtr.Zero)
            {
                PdfiumNative.FORM_ForceToKillFocus(_form);
            }
        });

        /// <summary>
        /// Whether a form field is under a point; used to show the right cursor and to route clicks.
        /// </summary>
        public Task<bool> HasFormFieldAtAsync(int pageIndex, PdfPoint point) => Thread.InvokeAsync(() =>
            _form != IntPtr.Zero && PdfiumNative.FPDFPage_HasFormFieldAtPoint(_form, GetPage(pageIndex), point.X, point.Y) >= 0);

        /// <summary>Closes the document on the PDFium thread, freeing its pages, form and embedded fonts.</summary>
        public ValueTask DisposeAsync() => new(Thread.InvokeAsync(CloseNative));

        /// <summary>
        /// A loaded page, cached for the life of the document so form fields keep their focus and state.
        /// Must be called on the PDFium thread.
        /// </summary>
        internal IntPtr GetPage(int index)
        {
            if (index < 0 || index >= PageCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index), $"Page {index + 1} doesn't exist.");
            }

            if (_pages.TryGetValue(index, out var node))
            {
                _pageOrder.Remove(node);
                _pageOrder.AddFirst(node);
                return node.Value.Page;
            }

            var page = PdfiumNative.FPDF_LoadPage(_document, index);
            if (page == IntPtr.Zero)
            {
                throw new PdfOperationException($"Page {index + 1} couldn't be read.");
            }

            if (_form != IntPtr.Zero)
            {
                PdfiumNative.FORM_OnAfterLoadPage(page, _form);
            }

            _pages[index] = _pageOrder.AddFirst((index, page));
            TrimPages();
            return page;
        }

        /// <summary>The number of pages currently loaded, for tests.</summary>
        internal Task<int> GetLoadedPageCountAsync() => Thread.InvokeAsync(() => _pages.Count);

        /// <summary>
        /// Closes the least recently used pages beyond <see cref="MaxLoadedPages"/>. A loaded page holds its parsed
        /// content and decoded images, which for scanned books is tens of megabytes a page. The page whose form field
        /// was last used stays loaded so typing in it keeps working.
        /// </summary>
        private void TrimPages()
        {
            var node = _pageOrder.Last;
            while (_pages.Count > MaxLoadedPages && node is not null)
            {
                var previous = node.Previous;
                if (node.Value.Index != _formPage)
                {
                    ClosePage(node.Value.Page);
                    _pages.Remove(node.Value.Index);
                    _pageOrder.Remove(node);
                }

                node = previous;
            }
        }

        private void ClosePage(IntPtr page)
        {
            if (_form != IntPtr.Zero)
            {
                PdfiumNative.FORM_OnBeforeClosePage(page, _form);
            }

            PdfiumNative.FPDF_ClosePage(page);
        }

        /// <summary>
        /// Closes every cached page. Required before pages are deleted, moved or inserted, because cached handles
        /// are keyed by index. Must be called on the PDFium thread.
        /// </summary>
        internal void ReleasePages()
        {
            if (_form != IntPtr.Zero)
            {
                PdfiumNative.FORM_ForceToKillFocus(_form);
            }

            foreach (var (_, page) in _pageOrder)
            {
                ClosePage(page);
            }

            _pages.Clear();
            _pageOrder.Clear();
            _formPage = -1;
        }

        /// <summary>
        /// Re-reads the page count after pages were added or removed. Must be called on the PDFium thread.
        /// </summary>
        internal void RefreshPageCount() => PageCount = PdfiumNative.FPDF_GetPageCount(_document);

        internal PageInfo GetPageInfo(int index)
        {
            var page = GetPage(index);
            PdfiumNative.FPDF_GetPageBoundingBox(page, out var box);
            var rotation = PdfiumNative.FPDFPage_GetRotation(page);
            return new PageInfo(index, box.Left, box.Bottom, box.Right - box.Left, box.Top - box.Bottom, rotation);
        }

        private RenderedPage Render(int pageIndex, double pixelsPerPoint, PixelRegion region, RenderOptions options)
        {
            var info = GetPageInfo(pageIndex);
            var page = GetPage(pageIndex);
            var (fullWidth, fullHeight) = PixelSize(info, pixelsPerPoint);
            var width = Math.Max(1, region.Width);
            var height = Math.Max(1, region.Height);
            var stride = width * 4;
            var pixels = new byte[stride * height];
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            var bitmap = IntPtr.Zero;
            try
            {
                bitmap = PdfiumNative.FPDFBitmap_CreateEx(width, height, PdfiumNative.BitmapBgra, handle.AddrOfPinnedObject(), stride);
                if (bitmap == IntPtr.Zero)
                {
                    throw new PdfOperationException("The page is too large to display at this zoom.");
                }

                PdfiumNative.FPDFBitmap_FillRect(bitmap, 0, 0, width, height, 0xFFFFFFFF);
                var flags = PdfiumNative.RenderAnnotations
                    | (options.ForPrinting ? PdfiumNative.RenderPrinting : PdfiumNative.RenderLcdText)
                    | (options.Grayscale ? PdfiumNative.RenderGrayscale : 0);
                // A negative start offset with the full-page size renders just the requested window of the page.
                PdfiumNative.FPDF_RenderPageBitmap(bitmap, page, -region.X, -region.Y, fullWidth, fullHeight, 0, flags);
                if (options.IncludeForms && _form != IntPtr.Zero)
                {
                    PdfiumNative.FPDF_FFLDraw(_form, bitmap, page, -region.X, -region.Y, fullWidth, fullHeight, 0, flags);
                }
            }
            finally
            {
                if (bitmap != IntPtr.Zero)
                {
                    PdfiumNative.FPDFBitmap_Destroy(bitmap);
                }

                handle.Free();
            }

            return new RenderedPage(pixels, width, height, stride);
        }

        private static unsafe (IntPtr Data, long Length) ReadToNative(string path)
        {
            const int Chunk = 16 * 1024 * 1024;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
            var length = stream.Length;
            var data = Marshal.AllocHGlobal((nint)Math.Max(1, length));
            try
            {
                long offset = 0;
                while (offset < length)
                {
                    var read = stream.Read(new Span<byte>((byte*)data + offset, (int)Math.Min(Chunk, length - offset)));
                    if (read == 0)
                    {
                        throw new IOException("The file ended sooner than expected; it may have changed while being read.");
                    }

                    offset += read;
                }
            }
            catch
            {
                Marshal.FreeHGlobal(data);
                throw;
            }

            return (data, length);
        }

        private void Load(byte[] bytes, string? password)
        {
            var data = Marshal.AllocHGlobal(Math.Max(1, bytes.Length));
            Marshal.Copy(bytes, 0, data, bytes.Length);
            LoadNative(data, bytes.Length, password);
        }

        /// <summary>Opens the document from native memory, taking ownership of it (freed on failure or on close).</summary>
        private void LoadNative(IntPtr data, long length, string? password)
        {
            _data = data;
            // PDFium reads from this buffer for as long as the document is open, so it is freed in CloseNative.
            _document = PdfiumNative.FPDF_LoadMemDocument64(_data, (nuint)length, password);
            if (_document == IntPtr.Zero)
            {
                var error = PdfiumNative.FPDF_GetLastError();
                Marshal.FreeHGlobal(_data);
                _data = IntPtr.Zero;
                if (error == PdfiumNative.ErrorPassword)
                {
                    throw new PdfPasswordException(!string.IsNullOrEmpty(password));
                }

                throw new PdfOperationException(error switch
                {
                    2 => "The file couldn't be read.",
                    3 => "The file isn't a PDF, or it is damaged.",
                    5 => "This document uses a security method that isn't supported.",
                    _ => "The document couldn't be opened.",
                });
            }

            _password = password;
            IsEncrypted = PdfiumNative.FPDF_GetSecurityHandlerRevision(_document) >= 0;
            IsSigned = PdfiumNative.FPDF_GetSignatureCount(_document) > 0;
            _fullSave = false;
            RefreshPageCount();
            HasForm = PdfiumNative.FPDF_GetFormType(_document) > 0;
            if (HasForm)
            {
                InitForms();
            }
        }

        /// <summary>
        /// Whether a form field's value was committed since the last call, and resets the flag. PDFium commits a
        /// text field when it loses focus (including when saving), and a check box or list when it is clicked.
        /// </summary>
        public bool TakeFormChanged() => Interlocked.Exchange(ref _formChanged, 0) == 1;

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        private static void OnFormChange(IntPtr formInfo)
        {
            if (FormOwners.TryGetValue(formInfo, out var owner))
            {
                Interlocked.Exchange(ref owner._formChanged, 1);
            }
        }

        private void InitForms()
        {
            // FPDF_FORMFILLINFO is a version number followed by optional callbacks; PDFium checks each callback for
            // null before calling it. The view re-renders after every form event, so only FFI_OnChange is set: it
            // reports when a field's value is committed, which marks the document changed.
            const int formInfoSize = 512;
            _formInfo = Marshal.AllocHGlobal(formInfoSize);
            unsafe
            {
                new Span<byte>((void*)_formInfo, formInfoSize).Clear();
                delegate* unmanaged[Cdecl]<IntPtr, void> onChange = &OnFormChange;
                Marshal.WriteIntPtr(_formInfo, OnChangeOffset, (IntPtr)onChange);
            }

            // An IPDF_JSPLATFORM turns on form JavaScript. Its callbacks (alerts, mail, print, browse) stay null, which
            // PDFium treats as "not supported", so scripts can calculate and format fields but can't reach outside.
            _jsPlatform = Marshal.AllocHGlobal(JsPlatformSize);
            unsafe
            {
                new Span<byte>((void*)_jsPlatform, JsPlatformSize).Clear();
            }

            Marshal.WriteInt32(_jsPlatform, JsPlatformVersion);
            Marshal.WriteIntPtr(_formInfo, JsPlatformOffset, _jsPlatform);
            // This PDFium build includes XFA, which requires version 2 of the form-fill interface. The extra version 2
            // callbacks stay null, which PDFium treats as not supported.
            Marshal.WriteInt32(_formInfo, 2);
            FormOwners[_formInfo] = this;
            _form = PdfiumNative.FPDFDOC_InitFormFillEnvironment(_document, _formInfo);
            if (_form != IntPtr.Zero)
            {
                // Tint fillable fields light blue, as PDF readers commonly do, so people can see what to fill in.
                PdfiumNative.FPDF_SetFormFieldHighlightColor(_form, 0, 0xFFE4DD);
                PdfiumNative.FPDF_SetFormFieldHighlightAlpha(_form, 100);

                // Document-level scripts define the helper functions that field calculations and formats call.
                PdfiumNative.FORM_DoDocumentJSAction(_form);
            }
        }

        /// <summary>The font made from <paramref name="data"/>, embedded on first use. Must be called on the PDFium thread.</summary>
        internal IntPtr EmbeddedFont(byte[] data)
        {
            if (_embeddedFonts.TryGetValue(data, out var font))
            {
                return font;
            }

            font = PdfiumNative.FPDFText_LoadFont(_document, data, (uint)data.Length, PdfiumNative.FontTrueType, 1);
            if (font != IntPtr.Zero)
            {
                _embeddedFonts[data] = font;
            }

            return font;
        }

        /// <summary>Closes a font from <see cref="PdfFontLoader"/>, unless it is an embedded one this document keeps.</summary>
        internal void ReleaseFont(IntPtr font)
        {
            if (font != IntPtr.Zero && !_embeddedFonts.ContainsValue(font))
            {
                PdfiumNative.FPDFFont_Close(font);
            }
        }

        private void CloseNative()
        {
            foreach (var font in _embeddedFonts.Values)
            {
                PdfiumNative.FPDFFont_Close(font);
            }

            _embeddedFonts.Clear();
            if (_document == IntPtr.Zero)
            {
                return;
            }

            ReleasePages();
            if (_form != IntPtr.Zero)
            {
                PdfiumNative.FPDFDOC_ExitFormFillEnvironment(_form);
                _form = IntPtr.Zero;
            }

            if (_formInfo != IntPtr.Zero)
            {
                FormOwners.TryRemove(_formInfo, out _);
                Marshal.FreeHGlobal(_formInfo);
                _formInfo = IntPtr.Zero;
            }

            if (_jsPlatform != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_jsPlatform);
                _jsPlatform = IntPtr.Zero;
            }

            PdfiumNative.FPDF_CloseDocument(_document);
            _document = IntPtr.Zero;
            if (_data != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_data);
                _data = IntPtr.Zero;
            }

            PageCount = 0;
        }
    }
}
