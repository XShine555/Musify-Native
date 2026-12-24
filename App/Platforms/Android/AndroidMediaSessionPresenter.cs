using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Media3.Session;
using Microsoft.Extensions.Logging;
using Musify.Native.Core.PlayBack.MediaSession;
using Musify.Native.Core.Services.Artwork;
using Musify.Native.Core.Services.Background;
using AndroidApplication = Android.App.Application;

namespace Musify.Native.Platforms.Android
{
    public sealed class AndroidMediaSessionPresenter : IMediaSessionPresenter, IDisposable
    {
        readonly Context _context = AndroidApplication.Context;

        readonly ArtworkDownloader _downloader;

        readonly BackgroundWork _background;

        readonly ILogger<AndroidMediaSessionPresenter> _logger;

        readonly MediaSessionPlayer _player;

        MediaSessionState? _state;

        byte[] _artwork = SessionArtwork.Empty;

        bool _isStarted;

        bool _isDisposed;

        public AndroidMediaSessionPresenter(
            ArtworkDownloader downloader,
            BackgroundWork background,
            ILogger<AndroidMediaSessionPresenter> logger)
        {
            _downloader = downloader;
            _background = background;
            _logger = logger;
            _player = new MediaSessionPlayer(
                Looper.MainLooper ?? throw new InvalidOperationException("The main looper is not available."));
            Session = CreateSession();
        }

        public event Action? PlayRequested
        {
            add => _player.PlayRequested += value;
            remove => _player.PlayRequested -= value;
        }

        public event Action? PauseRequested
        {
            add => _player.PauseRequested += value;
            remove => _player.PauseRequested -= value;
        }

        public event Action? NextRequested
        {
            add => _player.NextRequested += value;
            remove => _player.NextRequested -= value;
        }

        public event Action? PreviousRequested
        {
            add => _player.PreviousRequested += value;
            remove => _player.PreviousRequested -= value;
        }

        public event Action<double>? SeekRequested
        {
            add => _player.SeekRequested += value;
            remove => _player.SeekRequested -= value;
        }

        public MediaSession Session { get; }

        public void Show(MediaSessionState state)
        {
            if (_isDisposed)
                return;

            var previous = _state;
            _state = state;
            if (!_isStarted && !state.IsPlaying)
                return;

            if (previous?.CoverAddress != state.CoverAddress || !_isStarted)
                LoadArtwork(state.CoverAddress);

            _player.Show(state, _artwork);
            StartService();
        }

        public void Hide()
        {
            _state = null;
            if (!_isStarted)
                return;

            _isStarted = false;
            _player.Clear();
            _context.StopService(new Intent(_context, typeof(MusifyMediaService)));
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            Hide();
            _isDisposed = true;
            Session.Release();
            _player.Release();
        }

        MediaSession CreateSession()
        {
            var builder = new MediaSession.Builder(_context, _player);
            var launch = _context.PackageManager?.GetLaunchIntentForPackage(_context.PackageName ?? string.Empty);
            var activity = launch == null
                ? null
                : PendingIntent.GetActivity(
                    _context,
                    0,
                    launch,
                    PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
            if (activity != null)
                builder.SetSessionActivity(activity);

            return builder.Build() ?? throw new InvalidOperationException("The media session could not be created.");
        }

        void StartService()
        {
            if (_isStarted)
                return;

            try
            {
                _context.StartService(new Intent(_context, typeof(MusifyMediaService)));
                _isStarted = true;
            }
            catch (Java.Lang.IllegalStateException exception)
            {
                _logger.LogWarning(exception, "The media playback service could not start from the background.");
            }
        }

        void LoadArtwork(string? address)
        {
            _artwork = SessionArtwork.Empty;
            if (address != null)
                _background.Run(token => LoadArtworkAsync(address, token), "Load media session artwork");
        }

        async Task LoadArtworkAsync(string address, CancellationToken cancellationToken)
        {
            var image = await _downloader.DownloadAsync(address, cancellationToken);
            if (image == null)
                return;

            var artwork = await Task.Run(() => SessionArtwork.Prepare(image), cancellationToken);
            var state = _state;
            if (artwork == null || _isDisposed || state?.CoverAddress != address)
                return;

            _artwork = artwork;
            _player.Show(state, artwork);
        }
    }
}
