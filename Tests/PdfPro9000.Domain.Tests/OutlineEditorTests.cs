using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class OutlineEditorTests
    {
        // Chapter 1 (Section 1.1, Section 1.2), Chapter 2
        private static readonly OutlineItem Section11 = Leaf("Section 1.1", 1);
        private static readonly OutlineItem Section12 = Leaf("Section 1.2", 2);
        private static readonly OutlineItem Chapter1 = new("Chapter 1", 0, new[] { Section11, Section12 });
        private static readonly OutlineItem Chapter2 = Leaf("Chapter 2", 3);
        private static readonly IReadOnlyList<OutlineItem> Tree = new[] { Chapter1, Chapter2 };

        [Fact]
        public void PathOf_FindsNestedItems()
        {
            Assert.Equal(new[] { 0, 1 }, OutlineEditor.PathOf(Tree, Section12));
            Assert.Equal(new[] { 1 }, OutlineEditor.PathOf(Tree, Chapter2));
            Assert.Null(OutlineEditor.PathOf(Tree, Leaf("Elsewhere", 0)));
        }

        [Fact]
        public void Insert_AtTheEndOfChildren()
        {
            var tree = OutlineEditor.Insert(Tree, new[] { 0, 2 }, Leaf("Section 1.3", 2));

            Assert.Equal(new[] { "Section 1.1", "Section 1.2", "Section 1.3" }, tree[0].Children.Select(c => c.Title));
            Assert.Equal(2, Tree[0].Children.Count);
        }

        [Fact]
        public void Remove_TakesChildrenWithIt()
        {
            var tree = OutlineEditor.Remove(Tree, new[] { 0 });

            Assert.Equal(new[] { "Chapter 2" }, Titles(tree));
        }

        [Fact]
        public void Replace_Renames()
        {
            var tree = OutlineEditor.Replace(Tree, new[] { 0, 0 }, Section11 with { Title = "Intro" });

            Assert.Equal("Intro", OutlineEditor.Get(tree, new[] { 0, 0 }).Title);
            Assert.Equal(2, tree[0].Children.Count);
        }

        [Fact]
        public void Move_UpAndDownWithinSiblings()
        {
            var (down, path) = OutlineEditor.Move(Tree, new[] { 0, 0 }, 1);
            Assert.Equal(new[] { 0, 1 }, path);
            Assert.Equal(new[] { "Section 1.2", "Section 1.1" }, Titles(down[0].Children));

            var (same, samePath) = OutlineEditor.Move(Tree, new[] { 0 }, -1);
            Assert.Same(Tree, same);
            Assert.Equal(new[] { 0 }, samePath);
        }

        [Fact]
        public void Indent_BecomesLastChildOfSiblingAbove()
        {
            var (tree, path) = OutlineEditor.Indent(Tree, new[] { 1 });

            Assert.Equal(new[] { 0, 2 }, path);
            Assert.Equal(new[] { "Chapter 1" }, Titles(tree));
            Assert.Equal("Chapter 2", OutlineEditor.Get(tree, path).Title);
        }

        [Fact]
        public void Indent_FirstItemStaysPut()
        {
            var (tree, path) = OutlineEditor.Indent(Tree, new[] { 0, 0 });

            Assert.Same(Tree, tree);
            Assert.Equal(new[] { 0, 0 }, path);
        }

        [Fact]
        public void Outdent_LandsAfterItsParent()
        {
            var (tree, path) = OutlineEditor.Outdent(Tree, new[] { 0, 0 });

            Assert.Equal(new[] { 1 }, path);
            Assert.Equal(new[] { "Chapter 1", "Section 1.1", "Chapter 2" }, Titles(tree));
            Assert.Equal(new[] { "Section 1.2" }, Titles(tree[0].Children));

            var (top, topPath) = OutlineEditor.Outdent(Tree, new[] { 1 });
            Assert.Same(Tree, top);
            Assert.Equal(new[] { 1 }, topPath);
        }

        [Fact]
        public void BadPaths_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => OutlineEditor.Get(Tree, new[] { 5 }));
            Assert.Throws<ArgumentException>(() => OutlineEditor.Remove(Tree, Array.Empty<int>()));
            Assert.Throws<ArgumentOutOfRangeException>(() => OutlineEditor.Insert(Tree, new[] { 9 }, Leaf("x", 0)));
        }

        private static OutlineItem Leaf(string title, int page) => new(title, page, Array.Empty<OutlineItem>());

        private static string[] Titles(IReadOnlyList<OutlineItem> items) => items.Select(item => item.Title).ToArray();
    }
}
