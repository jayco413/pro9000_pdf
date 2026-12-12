namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Undo/redo for document edits, kept as whole-document snapshots. Each edit pushes the state from before the
    /// edit; undo swaps the current state for it. Also tracks whether there are changes since the last save.
    /// </summary>
    /// <typeparam name="T">The snapshot type, such as the saved bytes of a PDF.</typeparam>
    public sealed class SnapshotHistory<T>
    {
        private readonly List<T> _undo = new();
        private readonly List<T> _redo = new();
        private readonly int _limit;
        private readonly Func<T, long>? _sizeOf;
        private readonly long _budget;
        private int _savedDepth;
        private bool _savePointLost;

        /// <param name="limit">Most undo steps kept; older ones are dropped.</param>
        /// <param name="sizeOf">The memory a snapshot uses, in bytes; with <paramref name="budget"/>, limits total memory.</param>
        /// <param name="budget">
        /// Most bytes the kept snapshots may use. The oldest undo steps are dropped past it, but the latest one is
        /// always kept, so a single edit to a very large document can still be undone.
        /// </param>
        public SnapshotHistory(int limit = 50, Func<T, long>? sizeOf = null, long budget = long.MaxValue)
        {
            _limit = Math.Max(1, limit);
            _sizeOf = sizeOf;
            _budget = Math.Max(0, budget);
        }

        /// <summary>Raised after any change to the undo or redo steps or to the saved state.</summary>
        public event EventHandler? Changed;

        /// <summary>True when there is an edit to undo.</summary>
        public bool CanUndo => _undo.Count > 0;

        /// <summary>True when there is an undone edit to redo.</summary>
        public bool CanRedo => _redo.Count > 0;

        /// <summary>Number of undo steps kept.</summary>
        public int UndoCount => _undo.Count;

        /// <summary>True when the document differs from what was last saved.</summary>
        public bool IsDirty => _savePointLost || _undo.Count != _savedDepth;

        /// <summary>
        /// Records the state from before an edit the caller has just made. Clears the redo history.
        /// </summary>
        public void Push(T before)
        {
            if (_redo.Count > 0 && _savedDepth > _undo.Count)
            {
                // The saved state lived in the redo branch being discarded, so it can never be reached again.
                _savePointLost = true;
            }

            _redo.Clear();
            _undo.Add(before);
            if (_undo.Count > _limit)
            {
                DropOldest();
            }

            TrimToBudget();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Steps back. <paramref name="current"/> is the state being left, kept for redo.
        /// </summary>
        public bool TryUndo(T current, out T previous)
        {
            previous = default!;
            if (_undo.Count == 0)
            {
                return false;
            }

            previous = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(current);
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        /// <summary>
        /// Steps forward again. <paramref name="current"/> is the state being left, kept for undo.
        /// </summary>
        public bool TryRedo(T current, out T next)
        {
            next = default!;
            if (_redo.Count == 0)
            {
                return false;
            }

            next = _redo[^1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(current);
            TrimToBudget();
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        private void DropOldest()
        {
            _undo.RemoveAt(0);
            _savedDepth--;
            if (_savedDepth < 0)
            {
                _savePointLost = true;
            }
        }

        private void TrimToBudget()
        {
            if (_sizeOf is null)
            {
                return;
            }

            var total = _undo.Sum(_sizeOf) + _redo.Sum(_sizeOf);
            while (total > _budget && _undo.Count > 1)
            {
                total -= _sizeOf(_undo[0]);
                DropOldest();
            }
        }

        /// <summary>Records the current state as saved, so <see cref="IsDirty"/> is false until the next change.</summary>
        public void MarkSaved()
        {
            _savedDepth = _undo.Count;
            _savePointLost = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Forgets all undo and redo steps and treats the current state as saved.</summary>
        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
            _savedDepth = 0;
            _savePointLost = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
