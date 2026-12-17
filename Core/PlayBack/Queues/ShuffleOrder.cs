using Musify.Native.Core.Shared;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed class ShuffleOrder(IRandomSource random)
    {
        readonly List<int> _order = [];

        int _position;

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

        public int? MovePrevious()
        {
            if (_position == 0)
                return null;

            _position--;

            return _order[_position];
        }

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
