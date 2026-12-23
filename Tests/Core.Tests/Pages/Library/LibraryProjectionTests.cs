using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Tests.Pages.Library
{
    public sealed class LibraryProjectionTests
    {
        [Fact]
        public void ReconcileAppendsNewItemsWithOneAddEachAndNoOtherChange()
        {
            var target = new ObservableCollection<string> { "a", "b" };
            var actions = Record(target);

            target.Reconcile(["a", "b", "c", "d"]);

            Assert.Equal(new[] { "a", "b", "c", "d" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Add }, actions);
        }

        [Fact]
        public void ReconcileMovesAnExistingItemInsteadOfReplacingIt()
        {
            var target = new ObservableCollection<string> { "a", "b", "c" };
            var actions = Record(target);

            target.Reconcile(["c", "a", "b"]);

            Assert.Equal(new[] { "c", "a", "b" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Move }, actions);
        }

        [Fact]
        public void ReconcileReplacesAnItemThatIsNotPresentAndTrimsTheTail()
        {
            var target = new ObservableCollection<string> { "a", "b", "c" };
            var actions = Record(target);

            target.Reconcile(["a", "x"]);

            Assert.Equal(new[] { "a", "x" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Remove }, actions);
        }

        [Fact]
        public void ReconcileRemovesOneItemWithoutTouchingTheOthers()
        {
            var target = new ObservableCollection<string> { "a", "b", "c", "d" };
            var actions = Record(target);

            target.Reconcile(["a", "c", "d"]);

            Assert.Equal(new[] { "a", "c", "d" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Remove }, actions);
        }

        [Fact]
        public void ReconcileMovesAnItemDownWithOneChange()
        {
            var target = new ObservableCollection<string> { "a", "b", "c", "d" };
            var actions = Record(target);

            target.Reconcile(["b", "c", "a", "d"]);

            Assert.Equal(new[] { "b", "c", "a", "d" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Move }, actions);
        }

        [Fact]
        public void ReconcileFillsAnEmptyBatchedListWithOneChange()
        {
            var target = new BatchedObservableCollection<string>();
            var actions = Record(target);

            target.Reconcile(["a", "b", "c"]);

            Assert.Equal(new[] { "a", "b", "c" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Add }, actions);
        }

        [Fact]
        public void ReconcileDoesNothingWhenTheListsMatch()
        {
            var target = new ObservableCollection<string> { "a", "b" };
            var actions = Record(target);

            target.Reconcile(["a", "b"]);

            Assert.Empty(actions);
        }

        [Fact]
        public void ReconcileReachesTheRequestedOrderForRandomChanges()
        {
            var random = new Random(20240607);
            for (var round = 0; round < 300; round++)
            {
                var pool = Enumerable.Range(0, 12).Select(number => $"item{number}").ToArray();
                var target = new ObservableCollection<string>(pool.OrderBy(_ => random.Next()).Take(random.Next(0, 10)));
                var next = pool.OrderBy(_ => random.Next()).Take(random.Next(0, 10)).ToArray();

                target.Reconcile(next);

                Assert.Equal(next, target.ToArray());
            }
        }

        [Fact]
        public void ReconcileKeepsDuplicateItemsInTheRequestedOrder()
        {
            var target = new ObservableCollection<string> { "a", "b", "a" };

            target.Reconcile(["a", "a", "b", "a"]);

            Assert.Equal(new[] { "a", "a", "b", "a" }, target.ToArray());
        }

        static List<NotifyCollectionChangedAction> Record(ObservableCollection<string> target)
        {
            var actions = new List<NotifyCollectionChangedAction>();
            target.CollectionChanged += (_, eventArgs) => actions.Add(eventArgs.Action);

            return actions;
        }
    }
}
