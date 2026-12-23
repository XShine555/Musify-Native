using System.Collections.ObjectModel;

namespace Musify.Native.Core.Shared
{
    public static class CollectionExtensions
    {
        public static void Reconcile<T>(this ObservableCollection<T> target, IReadOnlyList<T> next)
            where T : notnull
        {
            if (target.Count == 0 && target is BatchedObservableCollection<T> batched)
            {
                batched.AppendRange(next);
                return;
            }

            new Reconciliation<T>(target, next).Apply();
        }

        sealed class Reconciliation<T>(ObservableCollection<T> target, IReadOnlyList<T> next)
            where T : notnull
        {
            readonly Dictionary<T, int> _remainingInTarget = CountOccurrences(target);

            readonly Dictionary<T, int> _remainingInNext = CountOccurrences(next);

            readonly Dictionary<T, int> _lastIndexInNext = FindLastIndexes(next);

            public void Apply()
            {
                for (var index = 0; index < next.Count; index++)
                {
                    Place(index, next[index]);
                    _remainingInNext[next[index]]--;
                }

                while (target.Count > next.Count)
                    target.RemoveAt(target.Count - 1);
            }

            void Place(int index, T wanted)
            {
                var isAhead = _remainingInTarget.GetValueOrDefault(wanted) > 0;
                while (isAhead && IsSurplus(index))
                {
                    _remainingInTarget[target[index]]--;
                    target.RemoveAt(index);
                }

                if (isAhead)
                {
                    BringForward(index, wanted);
                    _remainingInTarget[wanted]--;
                }
                else if (IsSurplus(index))
                {
                    _remainingInTarget[target[index]]--;
                    target[index] = wanted;
                }
                else
                {
                    target.Insert(index, wanted);
                }
            }

            void BringForward(int index, T wanted)
            {
                if (AreEqual(target[index], wanted))
                    return;

                if (AreEqual(target[index + 1], wanted))
                {
                    target.Move(index, Math.Min(_lastIndexInNext[target[index]], target.Count - 1));
                    return;
                }

                var found = index + 2;
                while (!AreEqual(target[found], wanted))
                    found++;

                target.Move(found, index);
            }

            bool IsSurplus(int index) =>
                index < target.Count
                && _remainingInTarget[target[index]] > _remainingInNext.GetValueOrDefault(target[index]);

            static bool AreEqual(T left, T right) => EqualityComparer<T>.Default.Equals(left, right);

            static Dictionary<T, int> CountOccurrences(IEnumerable<T> items)
            {
                var counts = new Dictionary<T, int>();
                foreach (var item in items)
                    counts[item] = counts.GetValueOrDefault(item) + 1;

                return counts;
            }

            static Dictionary<T, int> FindLastIndexes(IReadOnlyList<T> items)
            {
                var indexes = new Dictionary<T, int>();
                for (var index = 0; index < items.Count; index++)
                    indexes[items[index]] = index;

                return indexes;
            }
        }
    }
}
