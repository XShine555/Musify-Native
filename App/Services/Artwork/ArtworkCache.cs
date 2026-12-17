using Avalonia.Media.Imaging;

namespace Musify.Native.Services.Artwork
{
    // Not thread-safe: every member runs on the UI thread. A bitmap is disposed only when it is evicted
    // with no lease, so a bitmap that is still shown is never disposed.
    public sealed class ArtworkCache(long maximumBytes)
    {
        const int BytesPerPixel = 4;

        readonly Dictionary<ArtworkKey, Entry> _entries = [];

        readonly LinkedList<Entry> _recency = new LinkedList<Entry>();

        long _totalBytes;

        public long TotalBytes => _totalBytes;

        public int Count => _entries.Count;

        public ArtworkLease? TryAcquire(ArtworkKey key)
        {
            if (!_entries.TryGetValue(key, out var entry))
                return null;

            _recency.Remove(entry.Node);
            _recency.AddFirst(entry.Node);
            entry.LeaseCount++;

            return new ArtworkLease(entry.Bitmap, () => Release(entry));
        }

        // The cache owns the bitmap from here on, and disposes it when the key is already cached.
        // Call Trim after the callers took their leases.
        public void Add(ArtworkKey key, Bitmap bitmap)
        {
            if (_entries.ContainsKey(key))
            {
                bitmap.Dispose();
                return;
            }

            var entry = new Entry(key, bitmap, (long)bitmap.PixelSize.Width * bitmap.PixelSize.Height * BytesPerPixel);
            _entries[key] = entry;
            _recency.AddFirst(entry.Node);
            _totalBytes += entry.Bytes;
        }

        public void Trim()
        {
            var node = _recency.Last;
            while (_totalBytes > maximumBytes && node != null)
            {
                var previous = node.Previous;
                if (node.Value.LeaseCount == 0)
                    Remove(node.Value);

                node = previous;
            }
        }

        void Release(Entry entry)
        {
            entry.LeaseCount--;
            if (entry.LeaseCount == 0)
                Trim();
        }

        void Remove(Entry entry)
        {
            _entries.Remove(entry.Key);
            _recency.Remove(entry.Node);
            _totalBytes -= entry.Bytes;
            entry.Bitmap.Dispose();
        }

        sealed class Entry
        {
            public Entry(ArtworkKey key, Bitmap bitmap, long bytes)
            {
                Key = key;
                Bitmap = bitmap;
                Bytes = bytes;
                Node = new LinkedListNode<Entry>(this);
            }

            public ArtworkKey Key { get; }

            public Bitmap Bitmap { get; }

            public long Bytes { get; }

            public LinkedListNode<Entry> Node { get; }

            public int LeaseCount { get; set; }
        }
    }
}
