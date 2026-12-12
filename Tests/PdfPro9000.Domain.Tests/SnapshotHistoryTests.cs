using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class SnapshotHistoryTests
    {
        [Fact]
        public void UndoAndRedo_SwapStates()
        {
            var history = new SnapshotHistory<string>();
            history.Push("v1");

            Assert.True(history.TryUndo("v2", out var previous));
            Assert.Equal("v1", previous);
            Assert.True(history.TryRedo("v1", out var next));
            Assert.Equal("v2", next);
        }

        [Fact]
        public void IsDirty_FollowsTheSavePoint()
        {
            var history = new SnapshotHistory<string>();
            Assert.False(history.IsDirty);
            history.Push("v1");
            Assert.True(history.IsDirty);
            history.MarkSaved();
            Assert.False(history.IsDirty);
            history.TryUndo("v2", out _);
            Assert.True(history.IsDirty);
            history.TryRedo("v1", out _);
            Assert.False(history.IsDirty);
        }

        [Fact]
        public void PushAfterUndo_LosesASavePointInTheRedoBranch()
        {
            var history = new SnapshotHistory<string>();
            history.Push("v1");
            history.MarkSaved();
            history.TryUndo("v2", out _);

            history.Push("v1");

            Assert.True(history.IsDirty);
            Assert.False(history.CanRedo);
        }

        [Fact]
        public void Limit_DropsTheOldestSteps()
        {
            var history = new SnapshotHistory<int>(limit: 2);
            history.Push(1);
            history.Push(2);
            history.Push(3);

            Assert.Equal(2, history.UndoCount);
            history.TryUndo(4, out var a);
            history.TryUndo(3, out var b);
            Assert.Equal(new[] { 3, 2 }, new[] { a, b });
            Assert.False(history.CanUndo);
        }

        [Fact]
        public void Limit_DroppingTheSavePointKeepsTheDocumentDirty()
        {
            var history = new SnapshotHistory<int>(limit: 1);
            history.MarkSaved();
            history.Push(1);
            history.Push(2);

            history.TryUndo(3, out _);

            Assert.True(history.IsDirty);
        }

        [Fact]
        public void EmptyHistory_CannotUndoOrRedo()
        {
            var history = new SnapshotHistory<string>();

            Assert.False(history.TryUndo("x", out _));
            Assert.False(history.TryRedo("x", out _));
        }

        [Fact]
        public void Changed_IsRaised()
        {
            var history = new SnapshotHistory<string>();
            var count = 0;
            history.Changed += (_, _) => count++;

            history.Push("a");
            history.MarkSaved();
            history.Clear();

            Assert.Equal(3, count);
        }

        [Fact]
        public void Budget_DropsTheOldestStepsPastTheMemoryLimit()
        {
            var history = new SnapshotHistory<string>(50, s => s.Length, budget: 10);
            history.Push("aaaa");
            history.Push("bbbb");
            history.Push("cccc");

            Assert.Equal(2, history.UndoCount);
            Assert.True(history.TryUndo("now", out var previous));
            Assert.Equal("cccc", previous);
        }

        [Fact]
        public void Budget_AlwaysKeepsTheLatestStep()
        {
            var history = new SnapshotHistory<string>(50, s => s.Length, budget: 3);
            history.Push("far too large");

            Assert.Equal(1, history.UndoCount);
            Assert.True(history.IsDirty);
        }

        [Fact]
        public void Budget_DroppingTheSavePointKeepsTheDocumentDirty()
        {
            var history = new SnapshotHistory<string>(50, s => s.Length, budget: 8);
            history.MarkSaved();
            history.Push("aaaa");
            history.Push("bbbb");
            history.Push("cccc");
            Assert.True(history.TryUndo("dddd", out _));
            Assert.True(history.TryUndo("cccc", out _));

            Assert.True(history.IsDirty);
        }
    }
}
