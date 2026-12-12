using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Follows the drawing state through content streams (<c>q</c>, <c>Q</c>, <c>cm</c> and <c>Do</c>, into forms) to
    /// find how large each image is drawn, so images can be scaled down to the detail actually shown.
    /// </summary>
    public sealed class ImageUsageScanner
    {
        private const int MaxFormDepth = 12;
        private readonly Dictionary<int, (double Width, double Height)> _largest = new();

        /// <summary>The largest size, in points, each image (by id) was drawn at in everything scanned so far.</summary>
        public IReadOnlyDictionary<int, (double Width, double Height)> Largest => _largest;

        /// <summary>Scans one page's content, drawn with <paramref name="start"/> as the current matrix.</summary>
        public void Scan(IReadOnlyList<ContentOperator> content, IXObjectResolver resources, AffineMatrix start)
        {
            ArgumentNullException.ThrowIfNull(content);
            ArgumentNullException.ThrowIfNull(resources);
            Walk(content, resources, start, depth: 0);
        }

        private void Walk(IReadOnlyList<ContentOperator> content, IXObjectResolver resources, AffineMatrix start, int depth)
        {
            var saved = new Stack<AffineMatrix>();
            var current = start;
            foreach (var op in content)
            {
                switch (op.Name)
                {
                    case "q":
                        saved.Push(current);
                        break;
                    case "Q":
                        // Unbalanced Q in damaged files is ignored rather than ending the scan.
                        if (saved.Count > 0)
                        {
                            current = saved.Pop();
                        }

                        break;
                    case "cm" when op.Numbers.Count >= 6:
                        var n = op.Numbers;
                        current = new AffineMatrix(n[^6], n[^5], n[^4], n[^3], n[^2], n[^1]).Then(current);
                        break;
                    case "Do" when op.Operand is { } name && resources.Resolve(name) is { } target:
                        if (target.IsForm)
                        {
                            if (depth < MaxFormDepth && target.Resources is { } inner)
                            {
                                Walk(target.Content, inner, target.Matrix.Then(current), depth + 1);
                            }
                        }
                        else
                        {
                            Record(target.Id, current);
                        }

                        break;
                }
            }
        }

        private void Record(int id, AffineMatrix matrix)
        {
            // An image fills the unit square, so the matrix's column lengths are its drawn width and height.
            var width = Math.Sqrt((matrix.A * matrix.A) + (matrix.B * matrix.B));
            var height = Math.Sqrt((matrix.C * matrix.C) + (matrix.D * matrix.D));
            if (_largest.TryGetValue(id, out var known))
            {
                width = Math.Max(width, known.Width);
                height = Math.Max(height, known.Height);
            }

            _largest[id] = (width, height);
        }
    }
}
