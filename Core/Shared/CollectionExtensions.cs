using System.Collections.ObjectModel;

namespace Musify.Native.Core.Shared
{
    public static class CollectionExtensions
    {
        public static void Replace<T>(this ObservableCollection<T> collection, IEnumerable<T> items)
        {
            collection.Clear();
            collection.Append(items);
        }

        public static void Append<T>(this ObservableCollection<T> collection, IEnumerable<T> items)
        {
            foreach (var item in items)
                collection.Add(item);
        }
    }
}
