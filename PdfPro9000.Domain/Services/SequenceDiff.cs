using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// The shortest edit script between two sequences (Myers' algorithm), after trimming what they share at the start and
    /// end. Its cost grows with the square of the number of edits, so callers cap it.
    /// </summary>
    public static class SequenceDiff
    {
        /// <summary>The operations turning <paramref name="a"/> into <paramref name="b"/>, or null past <paramref name="maxEdits"/>.</summary>
        public static IReadOnlyList<DiffOperation>? Diff<T>(IReadOnlyList<T> a, IReadOnlyList<T> b, IEqualityComparer<T> comparer, int maxEdits)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(b);
            ArgumentNullException.ThrowIfNull(comparer);
            var prefix = 0;
            while (prefix < a.Count && prefix < b.Count && comparer.Equals(a[prefix], b[prefix]))
            {
                prefix++;
            }

            var suffix = 0;
            while (suffix < a.Count - prefix && suffix < b.Count - prefix && comparer.Equals(a[a.Count - 1 - suffix], b[b.Count - 1 - suffix]))
            {
                suffix++;
            }

            var n = a.Count - prefix - suffix;
            var m = b.Count - prefix - suffix;
            var middle = Middle(n, m, (x, y) => comparer.Equals(a[prefix + x], b[prefix + y]), maxEdits);
            if (middle is null)
            {
                return null;
            }

            var result = new List<DiffOperation>();
            Add(result, DiffKind.Equal, 0, prefix, 0, prefix);
            foreach (var op in middle)
            {
                Add(result, op.Kind, op.AStart + prefix, op.AEnd + prefix, op.BStart + prefix, op.BEnd + prefix);
            }

            Add(result, DiffKind.Equal, a.Count - suffix, a.Count, b.Count - suffix, b.Count);
            return result;
        }

        private static List<DiffOperation>? Middle(int n, int m, Func<int, int, bool> equal, int maxEdits)
        {
            var max = n + m;
            if (max == 0)
            {
                return new List<DiffOperation>();
            }

            var limit = Math.Min(max, maxEdits);
            var offset = limit + 1;
            var v = new int[(2 * limit) + 3];
            var trace = new List<int[]>();
            for (var d = 0; d <= limit; d++)
            {
                trace.Add((int[])v.Clone());
                for (var k = -d; k <= d; k += 2)
                {
                    var x = k == -d || (k != d && v[offset + k - 1] < v[offset + k + 1])
                        ? v[offset + k + 1]
                        : v[offset + k - 1] + 1;
                    var y = x - k;
                    while (x < n && y < m && equal(x, y))
                    {
                        x++;
                        y++;
                    }

                    v[offset + k] = x;
                    if (x >= n && y >= m)
                    {
                        return Backtrack(trace, offset, n, m, d);
                    }
                }
            }

            return null;
        }

        private static List<DiffOperation> Backtrack(List<int[]> trace, int offset, int n, int m, int edits)
        {
            var ops = new List<DiffOperation>();
            int x = n, y = m;
            for (var d = edits; d > 0; d--)
            {
                var v = trace[d];
                var k = x - y;
                var previousK = k == -d || (k != d && v[offset + k - 1] < v[offset + k + 1]) ? k + 1 : k - 1;
                var previousX = v[offset + previousK];
                var previousY = previousX - previousK;
                while (x > previousX && y > previousY)
                {
                    ops.Add(new DiffOperation(DiffKind.Equal, x - 1, x, y - 1, y));
                    x--;
                    y--;
                }

                ops.Add(x == previousX
                    ? new DiffOperation(DiffKind.Insert, x, x, y - 1, y)
                    : new DiffOperation(DiffKind.Delete, x - 1, x, y, y));
                x = previousX;
                y = previousY;
            }

            while (x > 0 && y > 0)
            {
                ops.Add(new DiffOperation(DiffKind.Equal, x - 1, x, y - 1, y));
                x--;
                y--;
            }

            ops.Reverse();
            var merged = new List<DiffOperation>();
            foreach (var op in ops)
            {
                Add(merged, op.Kind, op.AStart, op.AEnd, op.BStart, op.BEnd);
            }

            return merged;
        }

        /// <summary>Appends an operation, joining it to the last one when they are the same kind and touch.</summary>
        private static void Add(List<DiffOperation> ops, DiffKind kind, int aStart, int aEnd, int bStart, int bEnd)
        {
            if (aStart == aEnd && bStart == bEnd)
            {
                return;
            }

            if (ops.Count > 0 && ops[^1] is var last && last.Kind == kind && last.AEnd == aStart && last.BEnd == bStart)
            {
                ops[^1] = last with { AEnd = aEnd, BEnd = bEnd };
                return;
            }

            ops.Add(new DiffOperation(kind, aStart, aEnd, bStart, bEnd));
        }
    }
}
