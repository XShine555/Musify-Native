using Musify.Native.Core.Shared;

namespace Musify.Native.Core.PlayBack.Queues
{
    // The order in which a shuffled local queue plays. It is built once, so no track plays twice before the others.
    public sealed class ShuffleOrder(IRandomSource random)
    {
        readonly List<int> _order = [];

        int _position;

        // Starts a new order over the queue. The track that plays now stays first.
        public void Rebuild(int queueLength, int currentIndex)
        {
            _order.Clear();
            _position = 0;
            if (queueLength == 0)
                return;

            var others = Enumerable.Range(0, queueLength).Where(index => index != currentIndex).ToArray();
            Shuffle(others);

            if (currentIndex >= 0 && currentIndex < queueLength)
                _order.Add(currentIndex);

            _order.AddRange(others);
        }

        public void Clear()
        {
            _order.Clear();
            _position = 0;
        }

        // The queue index that plays next, or null when the order is used up and the queue does not repeat.
        public int? MoveNext(bool repeat)
        {
            if (_order.Count == 0)
                return null;

            if (_position + 1 < _order.Count)
            {
                _position++;
                return _order[_position];
            }

            if (!repeat)
                return null;

            RepeatOrder();

            return _order[_position];
        }

        // The queue index that played before, or null at the start of the order.
        public int? MovePrevious()
        {
            if (_position == 0)
                return null;

            _position--;

            return _order[_position];
        }

        // A new round starts with a new order, and the track that just ended does not open it again.
        void RepeatOrder()
        {
            var lastPlayed = _order[^1];
            var round = _order.ToArray();
            Shuffle(round);

            if (round.Length > 1 && round[0] == lastPlayed)
                (round[0], round[^1]) = (round[^1], round[0]);

            _order.Clear();
            _order.AddRange(round);
            _position = 0;
        }

        // Fisher-Yates: every permutation is equally likely.
        void Shuffle(int[] items)
        {
            for (var index = items.Length - 1; index > 0; index--)
            {
                var swapIndex = random.Next(index + 1);
                (items[index], items[swapIndex]) = (items[swapIndex], items[index]);
            }
        }
    }
}
