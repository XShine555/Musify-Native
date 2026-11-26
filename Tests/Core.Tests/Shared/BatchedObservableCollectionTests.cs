using System.Collections.Specialized;
using System.ComponentModel;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Tests.Shared
{
    public sealed class BatchedObservableCollectionTests
    {
        [Fact]
        public void ReplaceAllRaisesOneResetAndTheCountAndIndexerChanges()
        {
            var collection = new BatchedObservableCollection<string> { "a", "b" };
            var changes = new List<NotifyCollectionChangedEventArgs>();
            var properties = new List<string?>();
            collection.CollectionChanged += (_, change) => changes.Add(change);
            ((INotifyPropertyChanged)collection).PropertyChanged += (_, change) => properties.Add(change.PropertyName);

            collection.ReplaceAll(["c", "d", "e"]);

            Assert.Equal(new[] { "c", "d", "e" }, collection);
            Assert.Equal(NotifyCollectionChangedAction.Reset, Assert.Single(changes).Action);
            Assert.Equal(new[] { "Count", "Item[]" }, properties);
        }

        [Fact]
        public void ReplaceAllRaisesNothingWhenBothSidesAreEmpty()
        {
            var collection = new BatchedObservableCollection<string>();
            var changes = new List<NotifyCollectionChangedEventArgs>();
            collection.CollectionChanged += (_, change) => changes.Add(change);

            collection.ReplaceAll([]);

            Assert.Empty(changes);
        }

        [Fact]
        public void ReplaceAllCanEmptyAFilledCollection()
        {
            var collection = new BatchedObservableCollection<string> { "a" };
            var changes = new List<NotifyCollectionChangedEventArgs>();
            collection.CollectionChanged += (_, change) => changes.Add(change);

            collection.ReplaceAll([]);

            Assert.Empty(collection);
            Assert.Equal(NotifyCollectionChangedAction.Reset, Assert.Single(changes).Action);
        }

        [Fact]
        public void AppendRangeRaisesOneAddWithAllItemsAtTheEnd()
        {
            var collection = new BatchedObservableCollection<string> { "a" };
            var changes = new List<NotifyCollectionChangedEventArgs>();
            collection.CollectionChanged += (_, change) => changes.Add(change);

            collection.AppendRange(["b", "c"]);

            var change = Assert.Single(changes);
            Assert.Equal(NotifyCollectionChangedAction.Add, change.Action);
            Assert.Equal(1, change.NewStartingIndex);
            Assert.Equal(new[] { "b", "c" }, change.NewItems?.Cast<string>().ToArray());
            Assert.Equal(new[] { "a", "b", "c" }, collection);
        }

        [Fact]
        public void AppendRangeRaisesNothingForNoItems()
        {
            var collection = new BatchedObservableCollection<string> { "a" };
            var changes = new List<NotifyCollectionChangedEventArgs>();
            collection.CollectionChanged += (_, change) => changes.Add(change);

            collection.AppendRange([]);

            Assert.Empty(changes);
        }
    }
}
