using System.Threading.Channels;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;

namespace Musify.Native.Services.Artwork
{
    public sealed class ArtworkLoader(
        ArtworkDownloader downloader,
        BackgroundWork background,
        ILogger<ArtworkLoader> logger)
    {
        const int MaximumConcurrentLoads = 4;

        const int AssetPreviewWidthPixels = 512;

        const long MaximumCacheBytes = 64L * 1024 * 1024;

        readonly Channel<bool> _loadSlots = CreateLoadSlots();

        readonly ArtworkCache _cache = new ArtworkCache(MaximumCacheBytes);

        readonly Dictionary<ArtworkKey, PendingArtworkLoad> _pending = [];

        public void Load(ArtworkKey key, Action<ArtworkLease> onLoaded, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            var cached = _cache.TryAcquire(key);
            if (cached != null)
            {
                onLoaded(cached);
                return;
            }

            if (!_pending.TryGetValue(key, out var pending))
            {
                pending = new PendingArtworkLoad(key);
                _pending[key] = pending;
                background.Run(
                    applicationLifetime => LoadAsync(pending, applicationLifetime),
                    "Load artwork");
            }

            var subscriber = new ArtworkSubscriber(onLoaded);
            pending.Subscribers.Add(subscriber);
            subscriber.Registration = cancellationToken.Register(() => OnSubscriberCancelled(pending, subscriber));
        }

        public void LoadAsset(UploadAsset asset, Action<Bitmap> onLoaded, CancellationToken cancellationToken) =>
            background.Run(
                async applicationLifetime =>
                {
                    var bitmap = await Task.Run(() => DecodeAssetAsync(asset), applicationLifetime);
                    if (bitmap == null)
                        return;

                    if (cancellationToken.IsCancellationRequested)
                        bitmap.Dispose();
                    else
                        onLoaded(bitmap);
                },
                "Load upload cover");

        async Task<Bitmap?> DecodeAssetAsync(UploadAsset asset)
        {
            await using var stream = await asset.OpenRead();
            try
            {
                return Bitmap.DecodeToWidth(stream, AssetPreviewWidthPixels);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException)
            {
                logger.LogDebug(exception, "The upload cover could not be decoded.");

                return null;
            }
        }

        void OnSubscriberCancelled(PendingArtworkLoad pending, ArtworkSubscriber subscriber)
        {
            if (Dispatcher.UIThread.CheckAccess())
                Unsubscribe(pending, subscriber);
            else
                Dispatcher.UIThread.Post(() => Unsubscribe(pending, subscriber));
        }

        void Unsubscribe(PendingArtworkLoad pending, ArtworkSubscriber subscriber)
        {
            if (!pending.Subscribers.Remove(subscriber))
                return;

            subscriber.Registration.Dispose();
            if (pending.Subscribers.Count > 0)
                return;

            Forget(pending);
            pending.Cancel();
        }

        void Forget(PendingArtworkLoad pending)
        {
            if (_pending.TryGetValue(pending.Key, out var current) && ReferenceEquals(current, pending))
                _pending.Remove(pending.Key);
        }

        async Task LoadAsync(PendingArtworkLoad pending, CancellationToken applicationLifetime)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(applicationLifetime, pending.Token);
            var cancellationToken = linked.Token;
            try
            {
                await _loadSlots.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await Task.Run(() => DownloadAndShowAsync(pending, cancellationToken), cancellationToken)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _loadSlots.Writer.TryWrite(true);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("The artwork request was cancelled.");
            }
            finally
            {
                Dispatcher.UIThread.Post(() => Abandon(pending), DispatcherPriority.Background);
            }
        }

        async Task DownloadAndShowAsync(PendingArtworkLoad pending, CancellationToken cancellationToken)
        {
            var bytes = await downloader.DownloadAsync(pending.Key.Address, cancellationToken);
            if (bytes == null)
                return;

            cancellationToken.ThrowIfCancellationRequested();
            using var stream = new MemoryStream(bytes, writable: false);
            Bitmap bitmap;
            try
            {
                bitmap = Bitmap.DecodeToWidth(stream, pending.Key.WidthPixels);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException)
            {
                logger.LogDebug(exception, "The artwork could not be decoded.");
                return;
            }

            try
            {
                await Dispatcher.UIThread.InvokeAsync(
                    () =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        Complete(pending, bitmap);
                    },
                    DispatcherPriority.Background,
                    cancellationToken);
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        void Complete(PendingArtworkLoad pending, Bitmap bitmap)
        {
            Forget(pending);
            _cache.Add(pending.Key, bitmap);

            var subscribers = pending.Subscribers.ToArray();
            pending.Subscribers.Clear();
            foreach (var subscriber in subscribers)
            {
                subscriber.Registration.Dispose();
                var lease = _cache.TryAcquire(pending.Key);
                if (lease != null)
                    subscriber.OnLoaded(lease);
            }

            _cache.Trim();
        }

        void Abandon(PendingArtworkLoad pending)
        {
            Forget(pending);
            foreach (var subscriber in pending.Subscribers)
                subscriber.Registration.Dispose();

            pending.Subscribers.Clear();
            pending.Dispose();
        }

        static Channel<bool> CreateLoadSlots()
        {
            var slots = Channel.CreateBounded<bool>(MaximumConcurrentLoads);
            for (var index = 0; index < MaximumConcurrentLoads; index++)
                slots.Writer.TryWrite(true);

            return slots;
        }

        sealed class ArtworkSubscriber(Action<ArtworkLease> onLoaded)
        {
            public Action<ArtworkLease> OnLoaded { get; } = onLoaded;

            public CancellationTokenRegistration Registration { get; set; }
        }

        sealed class PendingArtworkLoad : IDisposable
        {
            readonly CancellationTokenSource _cancellation = new CancellationTokenSource();

            public PendingArtworkLoad(ArtworkKey key)
            {
                Key = key;
                Token = _cancellation.Token;
            }

            public ArtworkKey Key { get; }

            public CancellationToken Token { get; }

            public List<ArtworkSubscriber> Subscribers { get; } = [];

            public void Cancel() => _cancellation.Cancel();

            public void Dispose() => _cancellation.Dispose();
        }
    }
}
