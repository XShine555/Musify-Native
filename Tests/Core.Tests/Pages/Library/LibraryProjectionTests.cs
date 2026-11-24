using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Musify.Native.Core.Pages.Library;

namespace Musify.Native.Core.Tests.Pages.Library
{
    public sealed class LibraryProjectionTests
    {
        [Fact]
        public void ReconcileAppendsNewItemsWithOneAddEachAndNoOtherChange()
        {
            var target = new ObservableCollection<string> { "a", "b" };
            var actions = Record(target);

            LibraryProjection.Reconcile(target, ["a", "b", "c", "d"]);

            Assert.Equal(new[] { "a", "b", "c", "d" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Add }, actions);
        }

        [Fact]
        public void ReconcileMovesAnExistingItemInsteadOfReplacingIt()
        {
            var target = new ObservableCollection<string> { "a", "b", "c" };
            var actions = Record(target);

            LibraryProjection.Reconcile(target, ["c", "a", "b"]);

            Assert.Equal(new[] { "c", "a", "b" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Move }, actions);
        }

        [Fact]
        public void ReconcileReplacesAnItemThatIsNotPresentAndTrimsTheTail()
        {
            var target = new ObservableCollection<string> { "a", "b", "c" };
            var actions = Record(target);

            LibraryProjection.Reconcile(target, ["a", "x"]);

            Assert.Equal(new[] { "a", "x" }, target.ToArray());
            Assert.Equal(new[] { NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Remove }, actions);
        }

        [Fact]
        public void ReconcileDoesNothingWhenTheListsMatch()
        {
            var target = new ObservableCollection<string> { "a", "b" };
            var actions = Record(target);

            LibraryProjection.Reconcile(target, ["a", "b"]);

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

                LibraryProjection.Reconcile(target, next);

                Assert.Equal(next, target.ToArray());
            }
        }

        [Fact]
        public void ReconcileKeepsDuplicateItemsInTheRequestedOrder()
        {
            var target = new ObservableCollection<string> { "a", "b", "a" };

            LibraryProjection.Reconcile(target, ["a", "a", "b", "a"]);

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
