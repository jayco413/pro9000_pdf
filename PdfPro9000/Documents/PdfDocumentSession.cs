using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Documents
{
    /// <summary>
    /// One open document: the PDFium document, its file, undo history, page list and cached page text.
    /// Every edit goes through <see cref="ModifyAsync"/> or <see cref="ReplaceAsync"/>, which snapshot the document
    /// first so it can be undone. Use from the UI thread only.
    /// </summary>
    public sealed class PdfDocumentSession : IAsyncDisposable
    {
        private readonly Dictionary<int, Task<PageText>> _text = new();
        private DocumentSnapshot? _pendingFormSnapshot;
        private bool _formTyping;
        private bool _busy;

        private PdfDocumentSession(PdfiumDocument document, string? filePath, string? password, string? suggestedName, IReadOnlyList<PageInfo> pages, long undoBudgetBytes)
        {
            History = new SnapshotHistory<DocumentSnapshot>(50, snapshot => snapshot.Bytes.LongLength, undoBudgetBytes);
            Document = document;
            FilePath = filePath;
            Password = password;
            SuggestedName = suggestedName;
            Pages = pages;
            History.Changed += (_, _) => StateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Raised after an edit, undo or redo changed the document's content.</summary>
        public event EventHandler<DocumentChange>? Changed;

        /// <summary>Raised when the title, dirty state or file changes.</summary>
        public event EventHandler? StateChanged;

        /// <summary>The open PDFium document. Edit it through <see cref="ModifyAsync"/> so changes can be undone.</summary>
        public PdfiumDocument Document { get; }

        /// <summary>The file the document was opened from or last saved to; null for a new document not saved yet.</summary>
        public string? FilePath { get; private set; }

        /// <summary>The password the document opens with; null when it has none. Changes when security is edited or undone.</summary>
        public string? Password { get; private set; }

        /// <summary>Name for a new document that has no file yet, such as "Combined.pdf".</summary>
        public string? SuggestedName { get; }

        /// <summary>The size and rotation of each page, refreshed after every change.</summary>
        public IReadOnlyList<PageInfo> Pages { get; private set; }

        /// <summary>The undo and redo snapshots; also tracks whether the document has changed since it was saved.</summary>
        public SnapshotHistory<DocumentSnapshot> History { get; }

        /// <summary>Incremented on every content change, so views can tell their renders are out of date.</summary>
        public int Version { get; private set; }

        /// <summary>The file name shown to the person, or the suggested or default name for a document with no file.</summary>
        public string DisplayName => FilePath is null ? SuggestedName ?? "Untitled.pdf" : Path.GetFileName(FilePath);

        /// <summary>True when the document has changes that aren't saved, including a new document with no file and form typing not yet committed.</summary>
        public bool IsDirty => FilePath is null || History.IsDirty || _formTyping;

        /// <summary>The tab title: the display name, marked when there are unsaved changes.</summary>
        public string Title => TabTitleFormatter.Tab(DisplayName, IsDirty);

        /// <summary>
        /// Opens a file, asking for a password as many times as needed.
        /// </summary>
        /// <param name="askPassword">Called with whether a wrong password was given; returns null to give up.</param>
        /// <returns>The session, or null when the person canceled the password prompt.</returns>
        /// <param name="undoBudgetBytes">Most memory the undo history may use.</param>
        /// <param name="path">The PDF file to open.</param>
        public static Task<PdfDocumentSession?> OpenAsync(string path, Func<bool, Task<string?>> askPassword, long undoBudgetBytes = long.MaxValue) =>
            OpenWithPasswordAsync(password => PdfiumDocument.OpenFileAsync(path, password), path, null, askPassword, undoBudgetBytes);

        /// <summary>Opens a document from memory, such as one just combined or created.</summary>
        public static Task<PdfDocumentSession?> FromBytesAsync(byte[] bytes, string? filePath, string? suggestedName, Func<bool, Task<string?>> askPassword, long undoBudgetBytes = long.MaxValue) =>
            OpenWithPasswordAsync(password => PdfiumDocument.OpenAsync(bytes, password), filePath, suggestedName, askPassword, undoBudgetBytes);

        private static async Task<PdfDocumentSession?> OpenWithPasswordAsync(Func<string?, Task<PdfiumDocument>> open, string? filePath, string? suggestedName, Func<bool, Task<string?>> askPassword, long undoBudgetBytes)
        {
            string? password = null;
            while (true)
            {
                try
                {
                    var document = await open(password);
                    var pages = await document.GetPagesAsync();
                    return new PdfDocumentSession(document, filePath, password, suggestedName, pages, undoBudgetBytes);
                }
                catch (PdfPasswordException ex)
                {
                    password = await askPassword(ex.PasswordWasGiven);
                    if (password is null)
                    {
                        return null;
                    }
                }
            }
        }

        /// <summary>The text of a page, read once and cached until the document changes.</summary>
        public Task<PageText> GetTextAsync(int pageIndex)
        {
            if (!_text.TryGetValue(pageIndex, out var task))
            {
                task = new PdfTextReader(Document).GetPageTextAsync(pageIndex);
                _text[pageIndex] = task;
            }

            return task;
        }

        /// <summary>
        /// The page's text if it has already been read; starts reading it otherwise. Lets mouse handling use text
        /// without waiting.
        /// </summary>
        public bool TryGetText(int pageIndex, out PageText text)
        {
            var task = GetTextAsync(pageIndex);
            if (task.IsCompletedSuccessfully)
            {
                text = task.GetAwaiter().GetResult();
                return true;
            }

            text = PageText.Empty(pageIndex);
            return false;
        }

        /// <summary>
        /// Runs an edit on the open document as one undoable step.
        /// </summary>
        public async Task ModifyAsync(Func<Task> change, DocumentChange kind)
        {
            using var scope = EnterBusy();
            var before = await SnapshotAsync();
            try
            {
                await change();
            }
            catch
            {
                // Put back exactly what was there so a half-done edit never stays in the document.
                await Document.ReloadAsync(before.Bytes, before.Password);
                await RefreshAsync(DocumentChange.Structure);
                throw;
            }

            History.Push(before);
            await RefreshAsync(kind);
        }

        /// <summary>
        /// Replaces the whole document with a transformed copy (metadata, security) as one undoable step.
        /// </summary>
        /// <param name="transform">Turns the current bytes into the new bytes.</param>
        /// <param name="newPassword">The password the new bytes open with.</param>
        public async Task ReplaceAsync(Func<byte[], Task<byte[]>> transform, string? newPassword)
        {
            using var scope = EnterBusy();
            var before = await SnapshotAsync();
            var after = await transform(before.Bytes);
            await Document.ReloadAsync(after, newPassword);
            Password = newPassword;
            History.Push(before);
            await RefreshAsync(DocumentChange.Structure);
        }

        /// <summary>Restores the document as it was before the last change, if there is one to undo.</summary>
        public async Task UndoAsync()
        {
            using var scope = EnterBusy();
            var current = await SnapshotAsync();
            if (History.TryUndo(current, out var previous))
            {
                await RestoreAsync(previous);
            }
        }

        /// <summary>Reapplies the last undone change, if there is one.</summary>
        public async Task RedoAsync()
        {
            using var scope = EnterBusy();
            var current = await SnapshotAsync();
            if (History.TryRedo(current, out var next))
            {
                await RestoreAsync(next);
            }
        }

        /// <summary>The document as it would be saved now.</summary>
        public async Task<byte[]> GetBytesAsync() => (await SnapshotAsync()).Bytes;

        /// <summary>
        /// Saves to a file. Writes a temporary file next to it first, so a failed save never leaves a broken file.
        /// </summary>
        public async Task SaveAsync(string path)
        {
            using var scope = EnterBusy();
            var snapshot = await SnapshotAsync();
            var temp = path + ".pdfpro9000.tmp";
            await File.WriteAllBytesAsync(temp, snapshot.Bytes);
            File.Move(temp, path, overwrite: true);
            FilePath = path;
            History.MarkSaved();
            _formTyping = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Call before a click goes into a form field. Keeps a copy of the document from before the field is
        /// edited; it becomes an undo step when PDFium reports the field's value was committed.
        /// </summary>
        public async Task BeginFormInteractionAsync()
        {
            if (_pendingFormSnapshot is null && !_busy)
            {
                _pendingFormSnapshot = await SnapshotAsync();
            }
        }

        /// <summary>Call after typing into a field: the document now has unsaved changes.</summary>
        public void NoteFormTyping()
        {
            if (!_formTyping)
            {
                _formTyping = true;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Call after any form event: records a committed field value as an undo step.</summary>
        public void CheckFormCommitted()
        {
            if (!Document.TakeFormChanged())
            {
                return;
            }

            _formTyping = false;
            if (_pendingFormSnapshot is not null)
            {
                History.Push(_pendingFormSnapshot);
                _pendingFormSnapshot = null;
            }

            Version++;
            _text.Clear();
            Changed?.Invoke(this, DocumentChange.Content);
        }

        /// <summary>Closes the PDFium document and frees its memory.</summary>
        public ValueTask DisposeAsync() => Document.DisposeAsync();

        private async Task<DocumentSnapshot> SnapshotAsync()
        {
            // Saving commits a focused form field, so pick up that edit as its own undo step first.
            var bytes = await Document.SaveAsync();
            if (Document.TakeFormChanged())
            {
                _formTyping = false;
                if (_pendingFormSnapshot is not null)
                {
                    History.Push(_pendingFormSnapshot);
                }

                Version++;
                _text.Clear();
            }

            _pendingFormSnapshot = null;
            return new DocumentSnapshot(bytes, Password);
        }

        private async Task RestoreAsync(DocumentSnapshot snapshot)
        {
            await Document.ReloadAsync(snapshot.Bytes, snapshot.Password);
            Password = snapshot.Password;
            await RefreshAsync(DocumentChange.Structure);
        }

        private async Task RefreshAsync(DocumentChange kind)
        {
            Pages = await Document.GetPagesAsync();
            _text.Clear();
            Version++;
            Changed?.Invoke(this, kind);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private BusyScope EnterBusy()
        {
            if (_busy)
            {
                throw new InvalidOperationException("Another change to this document is still running.");
            }

            _busy = true;
            return new BusyScope(() => _busy = false);
        }
    }
}
