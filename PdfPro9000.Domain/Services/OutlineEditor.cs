using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Edits a bookmark tree without changing the original. A bookmark is addressed by its path: its position in the
    /// top-level list, then in its parent's children, and so on.
    /// </summary>
    public static class OutlineEditor
    {
        /// <summary>Finds <paramref name="item"/> (the same instance) in the tree; null when it isn't there.</summary>
        public static IReadOnlyList<int>? PathOf(IReadOnlyList<OutlineItem> tree, OutlineItem item)
        {
            ArgumentNullException.ThrowIfNull(tree);
            for (var i = 0; i < tree.Count; i++)
            {
                if (ReferenceEquals(tree[i], item))
                {
                    return new[] { i };
                }

                if (PathOf(tree[i].Children, item) is { } inner)
                {
                    return new[] { i }.Concat(inner).ToArray();
                }
            }

            return null;
        }

        /// <summary>The bookmark at <paramref name="path"/>.</summary>
        public static OutlineItem Get(IReadOnlyList<OutlineItem> tree, IReadOnlyList<int> path)
        {
            ArgumentNullException.ThrowIfNull(tree);
            CheckPath(path);
            var list = tree;
            OutlineItem? item = null;
            foreach (var index in path)
            {
                if (index < 0 || index >= list.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(path), "There is no bookmark at that position.");
                }

                item = list[index];
                list = item.Children;
            }

            return item!;
        }

        /// <summary>Inserts <paramref name="item"/> at <paramref name="path"/>; the last index may equal the list's length.</summary>
        public static IReadOnlyList<OutlineItem> Insert(IReadOnlyList<OutlineItem> tree, IReadOnlyList<int> path, OutlineItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            CheckPath(path);
            return Update(tree, path.Take(path.Count - 1).ToArray(), siblings =>
            {
                var index = path[^1];
                if (index < 0 || index > siblings.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(path), "There is no bookmark at that position.");
                }

                var list = siblings.ToList();
                list.Insert(index, item);
                return list;
            });
        }

        /// <summary>A copy of the tree without the bookmark at <paramref name="path"/> (and its children). Throws when there is no bookmark there.</summary>
        public static IReadOnlyList<OutlineItem> Remove(IReadOnlyList<OutlineItem> tree, IReadOnlyList<int> path) =>
            Update(tree, Parent(path), siblings => siblings.Where((_, i) => i != Checked(siblings, path[^1])).ToArray());

        /// <summary>A copy of the tree with the bookmark at <paramref name="path"/> replaced by <paramref name="item"/>. Throws when there is no bookmark there.</summary>
        public static IReadOnlyList<OutlineItem> Replace(IReadOnlyList<OutlineItem> tree, IReadOnlyList<int> path, OutlineItem item) =>
            Update(tree, Parent(path), siblings => siblings.Select((old, i) => i == Checked(siblings, path[^1]) ? item : old).ToArray());

        /// <summary>
        /// Moves a bookmark one place up (<paramref name="offset"/> -1) or down (+1) among its siblings. Returns the
        /// tree unchanged, with the same path, when it is already first or last.
        /// </summary>
        public static (IReadOnlyList<OutlineItem> Tree, IReadOnlyList<int> Path) Move(IReadOnlyList<OutlineItem> tree, IReadOnlyList<int> path, int offset)
        {
            var item = Get(tree, path);
            var siblings = path.Count == 1 ? tree : Get(tree, Parent(path)).Children;
            var target = path[^1] + Math.Sign(offset);
            if (target < 0 || target >= siblings.Count)
            {
                return (tree, path);
            }

            var newPath = Parent(path).Append(target).ToArray();
            return (Insert(Remove(tree, path), newPath, item), newPath);
        }

        /// <summary>
        /// Makes a bookmark the last child of the sibling above it. Unchanged when it has no sibling above.
        /// </summary>
        public static (IReadOnlyList<OutlineItem> Tree, IReadOnlyList<int> Path) Indent(IReadOnlyList<OutlineItem> tree, IReadOnlyList<int> path)
        {
            var item = Get(tree, path);
            if (path[^1] == 0)
            {
                return (tree, path);
            }

            var abovePath = Parent(path).Append(path[^1] - 1).ToArray();
            var above = Get(tree, abovePath);
            var newPath = abovePath.Append(above.Children.Count).ToArray();
            return (Insert(Remove(tree, path), newPath, item), newPath);
        }

        /// <summary>
        /// Moves a bookmark out of its parent, to just after the parent. Unchanged when it is already at the top level.
        /// </summary>
        public static (IReadOnlyList<OutlineItem> Tree, IReadOnlyList<int> Path) Outdent(IReadOnlyList<OutlineItem> tree, IReadOnlyList<int> path)
        {
            var item = Get(tree, path);
            if (path.Count == 1)
            {
                return (tree, path);
            }

            var parent = Parent(path);
            var newPath = Parent(parent).Append(parent[^1] + 1).ToArray();
            return (Insert(Remove(tree, path), newPath, item), newPath);
        }

        private static IReadOnlyList<OutlineItem> Update(IReadOnlyList<OutlineItem> tree, IReadOnlyList<int> parentPath, Func<IReadOnlyList<OutlineItem>, IReadOnlyList<OutlineItem>> change)
        {
            ArgumentNullException.ThrowIfNull(tree);
            if (parentPath.Count == 0)
            {
                return change(tree);
            }

            var index = Checked(tree, parentPath[0]);
            var parent = tree[index];
            var children = Update(parent.Children, parentPath.Skip(1).ToArray(), change);
            return tree.Select((item, i) => i == index ? parent with { Children = children } : item).ToArray();
        }

        private static int[] Parent(IReadOnlyList<int> path)
        {
            CheckPath(path);
            return path.Take(path.Count - 1).ToArray();
        }

        private static int Checked(IReadOnlyList<OutlineItem> list, int index) =>
            index >= 0 && index < list.Count ? index : throw new ArgumentOutOfRangeException(nameof(index), "There is no bookmark at that position.");

        private static void CheckPath(IReadOnlyList<int> path)
        {
            ArgumentNullException.ThrowIfNull(path);
            if (path.Count == 0)
            {
                throw new ArgumentException("A bookmark path needs at least one position.", nameof(path));
            }
        }
    }
}
