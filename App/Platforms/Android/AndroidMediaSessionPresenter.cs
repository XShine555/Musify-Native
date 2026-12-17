using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Media;
using Android.Media.Session;
using Android.OS;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;
using AndroidApplication = Android.App.Application;
using Musify.Native.Core.PlayBack.MediaSession;

namespace Musify.Native.Platforms.Android
{
    // Owns the MediaSession (lock screen, Bluetooth and headset buttons), the media notification and the foreground
    // service. Nothing is shown until this device starts playing; after that the controls stay (paused) until the
    // controller hides them. All members run on the UI thread, except the system callbacks, which only raise events.
    public sealed class AndroidMediaSessionPresenter : IMediaSessionPresenter, IDisposable
    {
        const string SessionTag = "Musify";

        readonly Context _context;

        readonly ArtworkDownloader _downloader;

        readonly BackgroundWork _background;

        readonly ILogger<AndroidMediaSessionPresenter> _logger;

        readonly MediaSession _session;

        readonly MediaNotificationFactory _notifications;

        readonly MediaActionReceiver _receiver;

        MediaSessionState? _state;

        Bitmap? _cover;

        CancellationTokenSource? _coverLoad;

        bool _isStarted;

        bool _isForeground;

        bool _isDisposed;

        public AndroidMediaSessionPresenter(
            ArtworkDownloader downloader,
            BackgroundWork background,
            ILogger<AndroidMediaSessionPresenter> logger)
        {
            _context = AndroidApplication.Context;
            _downloader = downloader;
            _background = background;
            _logger = logger;
            _notifications = new MediaNotificationFactory(_context);

            _session = new MediaSession(_context, SessionTag);
            _session.SetCallback(new MediaSessionCallback(
                () => PlayRequested?.Invoke(),
                () => PauseRequested?.Invoke(),
                () => NextRequested?.Invoke(),
                () => PreviousRequested?.Invoke(),
                positionMilliseconds => SeekRequested?.Invoke(positionMilliseconds / 1000d)));
            ConfigureSessionFlags();

            _receiver = new MediaActionReceiver(OnNotificationAction);
            RegisterReceiver();
        }

        public event Action? PlayRequested;

        public event Action? PauseRequested;

        public event Action? NextRequested;

        public event Action? PreviousRequested;

        public event Action<double>? SeekRequested;

        public void Show(MediaSessionState state)
        {
            if (_isDisposed)
                return;

            var previous = _state;
            _state = state;

            // Controls appear when playback starts here. A restored, paused queue does not claim the shade.
            if (!_isStarted && !state.IsPlaying)
                return;

            _isStarted = true;
            _session.Active = true;

            if (previous?.CoverAddress != state.CoverAddress)
                LoadCover(state.CoverAddress);

            Publish(state);
        }

        public void Hide()
        {
            _state = null;
            _isStarted = false;
            _isForeground = false;
            _coverLoad?.Cancel();
            _cover = null;

            if (_isDisposed)
                return;

            _session.Active = false;
            _notifications.GetManager().Cancel(MediaNotificationFactory.NotificationId);
            _context.StopService(new Intent(_context, typeof(MusifyMediaService)));
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            Hide();
            _isDisposed = true;
            _coverLoad?.Dispose();
            _context.UnregisterReceiver(_receiver);
            _session.Release();
            _session.Dispose();
        }

        void Publish(MediaSessionState state)
        {
            _session.SetMetadata(BuildMetadata(state));
            _session.SetPlaybackState(BuildPlayBackState(state));

            var notification = _notifications.Build(state, _cover, _session.SessionToken);

            if (state.IsPlaying)
            {
                _notifications.GetManager().Notify(MediaNotificationFactory.NotificationId, notification);
                StartForeground();

                return;
            }

            UpdatePausedNotification(notification);
        }

        // A paused notification is detached from the service so the user can swipe it away. A dismissed one is not
        // posted again by later updates; playing starts it again.
        void UpdatePausedNotification(Notification notification)
        {
            var manager = _notifications.GetManager();
            var isPosted = manager.GetActiveNotifications()
                ?.Any(posted => posted.Id == MediaNotificationFactory.NotificationId) == true;

            if (!isPosted)
                return;

            manager.Notify(MediaNotificationFactory.NotificationId, notification);

            if (!_isForeground)
                return;

            _isForeground = false;
            _context.StartService(new Intent(_context, typeof(MusifyMediaService)).SetAction(MusifyMediaService.ActionDemote));
        }

        void StartForeground()
        {
            if (_isForeground)
                return;

            try
            {
                var intent = new Intent(_context, typeof(MusifyMediaService));

                if (OperatingSystem.IsAndroidVersionAtLeast(26))
                    _context.StartForegroundService(intent);
                else
                    _context.StartService(intent);

                _isForeground = true;
            }
            catch (Java.Lang.IllegalStateException exception)
            {
                // Android 12+ refuses to start a foreground service while the app is in the background, for example
                // when another device hands playback over. Controls still work; the process just is not protected.
                _logger.LogWarning(exception, "The media playback service could not start in the foreground.");
            }
        }

        MediaMetadata BuildMetadata(MediaSessionState state)
        {
            var builder = new MediaMetadata.Builder()
                .PutString(MediaMetadata.MetadataKeyTitle, state.Title)
                ?.PutString(MediaMetadata.MetadataKeyArtist, state.Artist)
                ?.PutLong(MediaMetadata.MetadataKeyDuration, (long)(state.DurationSeconds * 1000))
                ?? throw new InvalidOperationException("The media metadata could not be created.");

            // Android 13+ draws the artwork behind the media controls from these keys, as Spotify does.
            if (_cover != null)
            {
                builder.PutBitmap(MediaMetadata.MetadataKeyAlbumArt, _cover);
                builder.PutBitmap(MediaMetadata.MetadataKeyArt, _cover);
                builder.PutBitmap(MediaMetadata.MetadataKeyDisplayIcon, _cover);
            }

            return builder.Build() ?? throw new InvalidOperationException("The media metadata could not be built.");
        }

        static PlaybackState BuildPlayBackState(MediaSessionState state)
        {
            var actions = PlaybackState.ActionPlay | PlaybackState.ActionPause | PlaybackState.ActionPlayPause;

            if (state.CanGoPrevious)
                actions |= PlaybackState.ActionSkipToPrevious;

            if (state.CanGoNext)
                actions |= PlaybackState.ActionSkipToNext;

            if (state.CanSeek)
                actions |= PlaybackState.ActionSeekTo;

            return new PlaybackState.Builder()
                .SetActions(actions)
                ?.SetState(
                    state.IsPlaying ? PlaybackStateCode.Playing : PlaybackStateCode.Paused,
                    (long)(state.PositionSeconds * 1000),
                    state.IsPlaying ? 1f : 0f,
                    SystemClock.ElapsedRealtime())
                ?.Build()
                ?? throw new InvalidOperationException("The playback state could not be built.");
        }

        void LoadCover(string? address)
        {
            _coverLoad?.Cancel();
            _coverLoad?.Dispose();
            _coverLoad = null;
            _cover = null;

            if (address == null)
                return;

            var load = new CancellationTokenSource();
            _coverLoad = load;
            _background.Run(token => LoadCoverAsync(address, load.Token, token), "Load media session artwork");
        }

        async Task LoadCoverAsync(string address, CancellationToken loadToken, CancellationToken applicationLifetime)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(loadToken, applicationLifetime);
            var bytes = await _downloader.DownloadAsync(address, linked.Token);

            if (bytes == null)
                return;

            var bitmap = await Task.Run(() => BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length), linked.Token);

            var state = _state;

            if (bitmap == null || linked.IsCancellationRequested || _isDisposed || state?.CoverAddress != address)
                return;

            _cover = bitmap;
            Publish(state);
        }

        void OnNotificationAction(string action)
        {
            switch (action)
            {
                case MediaNotificationFactory.ActionPlay:
                    PlayRequested?.Invoke();
                    break;
                case MediaNotificationFactory.ActionPause:
                    PauseRequested?.Invoke();
                    break;
                case MediaNotificationFactory.ActionNext:
                    NextRequested?.Invoke();
                    break;
                case MediaNotificationFactory.ActionPrevious:
                    PreviousRequested?.Invoke();
                    break;
                case MediaNotificationFactory.ActionDismissed:
                    _isForeground = false;
                    _context.StopService(new Intent(_context, typeof(MusifyMediaService)));
                    break;
            }
        }

        void RegisterReceiver()
        {
            var filter = new IntentFilter();
            filter.AddAction(MediaNotificationFactory.ActionPlay);
            filter.AddAction(MediaNotificationFactory.ActionPause);
            filter.AddAction(MediaNotificationFactory.ActionNext);
            filter.AddAction(MediaNotificationFactory.ActionPrevious);
            filter.AddAction(MediaNotificationFactory.ActionDismissed);

            if (OperatingSystem.IsAndroidVersionAtLeast(33))
                _context.RegisterReceiver(_receiver, filter, ReceiverFlags.NotExported);
            else
                _context.RegisterReceiver(_receiver, filter);
        }

        void ConfigureSessionFlags()
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
                return;

#pragma warning disable CA1422 // reason: before Android 8 the flags are required, from Android 8 they are always set
            _session.SetFlags(MediaSessionFlags.HandlesMediaButtons | MediaSessionFlags.HandlesTransportControls);
#pragma warning restore CA1422
        }
    }
}
