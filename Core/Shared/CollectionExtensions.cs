using System.Collections.ObjectModel;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Shared
{
    public static class CollectionExtensions
    {
        public static void Clear<T>(ObservableCollection<T> collection) => collection.Clear();

        public static void Replace<T>(ObservableCollection<T> collection, IEnumerable<T> items)
        {
            collection.Clear();
            foreach (var item in items)
                collection.Add(item);
        }

        public static void Append<T>(ObservableCollection<T> collection, IEnumerable<T> items)
        {
            foreach (var item in items)
                collection.Add(item);
        }

        public static void RemoveById(ObservableCollection<TrackViewModel> collection, Guid id)
        {
            var item = collection.FirstOrDefault(track => track.Id == id);
            if (item != null)
                collection.Remove(item);
        }
    }
}
