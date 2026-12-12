namespace PdfPro9000.Documents
{
    /// <summary>
    /// Runs an action when disposed; used to clear a "busy" flag however an operation ends.
    /// </summary>
    public sealed class BusyScope : IDisposable
    {
        private Action? _onDispose;

        /// <summary>Creates a scope that runs an action once when disposed.</summary>
        /// <param name="onDispose">Clears the busy flag, or does whatever else must happen when the operation ends.</param>
        public BusyScope(Action onDispose) => _onDispose = onDispose;

        /// <summary>Runs the action; later calls do nothing.</summary>
        public void Dispose()
        {
            _onDispose?.Invoke();
            _onDispose = null;
        }
    }
}
