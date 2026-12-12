namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Works out page moves for the Organize Pages view.
    /// </summary>
    public static class PageOrderCalculator
    {
        /// <summary>
        /// The destination index to pass to PDFium's move, which places the moved pages so that the first of them
        /// ends up at that index in the resulting document. <paramref name="dropIndex"/> is the gap the user dropped
        /// on, counted in the document before the move (0 = before the first page, pageCount = after the last).
        /// </summary>
        public static int MoveDestination(IReadOnlyList<int> moving, int dropIndex)
        {
            var before = moving.Count(p => p < dropIndex);
            return Math.Max(0, dropIndex - before);
        }

        /// <summary>
        /// The page order after moving <paramref name="moving"/> (in their current order) to <paramref name="destination"/>.
        /// Used to predict the result and to update selection after a move.
        /// </summary>
        public static IReadOnlyList<int> ApplyMove(int pageCount, IReadOnlyList<int> moving, int destination)
        {
            var sorted = moving.Distinct().OrderBy(p => p).ToList();
            var rest = Enumerable.Range(0, pageCount).Where(p => !sorted.Contains(p)).ToList();
            var at = Math.Clamp(destination, 0, rest.Count);
            rest.InsertRange(at, sorted);
            return rest;
        }
    }
}
