using System.Collections.ObjectModel;

namespace Musify.Native.Core.Shared
{
    public static class CollectionExtensions
    {
        // Applies the minimal moves, replaces and adds that turn target into next. The counts of the items still
        // ahead of the cursor tell whether an item can be moved up, so no index scans for items that are not there.
        public static void Reconcile<T>(this ObservableCollection<T> target, IReadOnlyList<T> next)
            where T : notnull
        {
            var ahead = new Dictionary<T, int>();
            foreach (var item in target)
                ahead[item] = ahead.GetValueOrDefault(item) + 1;

            for (var index = 0; index < next.Count; index++)
            {
                var item = next[index];
                if (index < target.Count && EqualityComparer<T>.Default.Equals(target[index], item))
                {
                    ahead[item]--;
                    continue;
                }

                if (ahead.GetValueOrDefault(item) > 0)
                {
                    var found = index + 1;
                    while (!EqualityComparer<T>.Default.Equals(target[found], item))
                        found++;

                    target.Move(found, index);
                    ahead[item]--;
                    continue;
                }

                if (index < target.Count)
                {
                    ahead[target[index]]--;
                    target[index] = item;
                }
                else
                {
                    target.Add(item);
                }
            }

            while (target.Count > next.Count)
                target.RemoveAt(target.Count - 1);
        }
    }
}
