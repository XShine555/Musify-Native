using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Musify.Native.Core.Shared
{
    // Bound lists react to every CollectionChanged event, so a bulk change raises exactly one.
    public sealed class BatchedObservableCollection<T> : ObservableCollection<T>
    {
        public void ReplaceAll(IEnumerable<T> items)
        {
            var replacement = items.ToList();
            if (replacement.Count == 0 && Count == 0)
                return;

            CheckReentrancy();

            Items.Clear();
            foreach (var item in replacement)
                Items.Add(item);

            RaiseCountAndIndexerChanged();
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }

        public void AppendRange(IEnumerable<T> items)
        {
            var appended = items.ToList();
            if (appended.Count == 0)
                return;

            CheckReentrancy();

            var startIndex = Count;
            foreach (var item in appended)
                Items.Add(item);

            RaiseCountAndIndexerChanged();
            OnCollectionChanged(
                new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, appended, startIndex));
        }

        void RaiseCountAndIndexerChanged()
        {
            OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        }
    }
}
