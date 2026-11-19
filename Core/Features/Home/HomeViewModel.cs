using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Features.Home
{
    public sealed class HomeViewModel : ObservableObject
    {
        readonly MusifyApiClient? _api;

        readonly Func<Track, TrackViewModel> _createTrack;

        readonly Func<CollectionViewModel, Task> _openCollection;

        readonly Func<CollectionViewModel, Task> _playCollection;

        readonly Func<IReadOnlyList<TrackViewModel>, Task> _playTracks;

        readonly Func<PlaybackContext, PlaybackStart, Task> _startRemotePlayback;

        readonly bool _hasRemotePlayback;

        readonly SessionState _session;

        bool _hasListeningStats;

        int _requestId;

        public HomeViewModel(MusifyApiClient? api, Func<Track, TrackViewModel> createTrack,
            Func<CollectionViewModel, Task> openCollection, Func<CollectionViewModel, Task> playCollection,
            Func<IReadOnlyList<TrackViewModel>, Task> playTracks,
            Func<PlaybackContext, PlaybackStart, Task> startRemotePlayback, bool hasRemotePlayback,
            SessionState session,
            ICommand signInCommand, ICommand exploreCommand)
        {
            _api = api;
            _createTrack = createTrack;
            _openCollection = openCollection;
            _playCollection = playCollection;
            _playTracks = playTracks;
            _startRemotePlayback = startRemotePlayback;
            _hasRemotePlayback = hasRemotePlayback;
            _session = session;
            SignInCommand = signInCommand;
            ExploreCommand = exploreCommand;

            ListenNowCommand = new AsyncRelayCommand(ListenNowAsync,
                () => RecentTracks.Count > 0 || Mixes.Any(collection => collection.Mix?.ItemCount > 0));

            RecentTracks.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(HasRecentTracks));
                NotifyPresentation();
            };
            Mixes.CollectionChanged += (_, _) => NotifyPresentation();
            HomePlaylists.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(HasHomePlaylists));
                NotifyPresentation();
            };
        }

        public ObservableCollection<TrackViewModel> RecentTracks { get; } = [];

        public ObservableCollection<CollectionViewModel> HomePlaylists { get; } = [];

        public ObservableCollection<CollectionViewModel> Mixes { get; } = [];

        public int ListeningTracksThisWeek { get; private set; }

        public int ListeningSecondsThisWeek { get; private set; }

        public int ListeningStreakDays { get; private set; }

        public bool HasListeningStats => _hasListeningStats;

        public bool HasHomeContent => RecentTracks.Count > 0 || Mixes.Count > 0 || HomePlaylists.Count > 0;

        public bool HasHomePlaylists => HomePlaylists.Count > 0;

        public bool HasMixes => Mixes.Count > 0;

        public string EmptyStateTitle => IsAnonymousHome
            ? "No podemos guardar tus gustos"
            : "You haven't explored anything yet.";

        public string EmptyStateDescription => IsAnonymousHome
            ? "No tienes una cuenta. Inicia sesión para guardar tus gustos y recibir recomendaciones personalizadas."
            : "Discover new music and find something you'll love.";

        public string EmptyStateActionLabel => IsAnonymousHome ? "Iniciar sesión" : "Explore music";

        public ICommand EmptyStateActionCommand => IsAnonymousHome ? SignInCommand : ExploreCommand;

        public bool HasRecentTracks => RecentTracks.Count > 0;

        public bool IsAnonymousHome => _session.CurrentUser == null;

        public string HomeNewSongsText => HasHomeContent && HasListeningStats
            ? ListeningTracksThisWeek.ToString(CultureInfo.CurrentCulture)
            : "0";

        public string HomeListeningTimeText => HasHomeContent && HasListeningStats
            ? $"{ListeningSecondsThisWeek / 3600}h {ListeningSecondsThisWeek % 3600 / 60}m" : "0h 0m";

        public string HomeStreakText => $"{(HasHomeContent && HasListeningStats ? ListeningStreakDays : 0)} days";

        public string ListeningTimeThisWeekText =>
            TimeSpan.FromSeconds(Math.Max(0, ListeningSecondsThisWeek)).ToString(@"h\:mm", CultureInfo.CurrentCulture);

        public ICommand SignInCommand { get; }

        public ICommand ExploreCommand { get; }

        public IAsyncRelayCommand ListenNowCommand { get; }

        public HomeLoadRequest BeginLoad(SessionLease lease)
        {
            var userId = lease.UserId;

            if (userId == null)
                throw new InvalidOperationException("A signed-in account is required to load personalized Home data.");
            lease.ThrowIfStale();

            return new(Interlocked.Increment(ref _requestId), userId, lease.Generation);
        }

        public void InvalidatePendingRequests() => Interlocked.Increment(ref _requestId);

        public void NotifyAccountStateChanged()
        {
            OnPropertyChanged(nameof(IsAnonymousHome));
            OnPropertyChanged(nameof(EmptyStateTitle));
            OnPropertyChanged(nameof(EmptyStateDescription));
            OnPropertyChanged(nameof(EmptyStateActionLabel));
            OnPropertyChanged(nameof(EmptyStateActionCommand));
        }

        public void SetHomePlaylists(IEnumerable<CollectionViewModel> playlists) => Replace(HomePlaylists, playlists);

        public void ClearForAnonymousInitialization()
        {
            InvalidatePendingRequests();
            Clear(Mixes);
            SetListeningStatsAvailable(isAvailable: false);
        }

        public void ClearForViewerChange()
        {
            InvalidatePendingRequests();
            Clear(RecentTracks);
            Clear(Mixes);
            Clear(HomePlaylists);

            ListeningTracksThisWeek = 0;
            ListeningSecondsThisWeek = 0;
            ListeningStreakDays = 0;

            OnPropertyChanged(nameof(ListeningTracksThisWeek));
            OnPropertyChanged(nameof(ListeningSecondsThisWeek));
            OnPropertyChanged(nameof(ListeningStreakDays));
            OnPropertyChanged(nameof(ListeningTimeThisWeekText));
            SetListeningStatsAvailable(isAvailable: false);
        }

        public async Task<Exception?> LoadMixesAsync(HomeLoadRequest request, SessionLease lease)
        {
            if (_api == null || !IsCurrentViewer(request, lease))
                return null;

            IReadOnlyList<Mix> mixes;
            try
            {
                mixes = await _api.Listening.GetMixesAsync(lease.Token);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                return IsCurrentViewer(request, lease) ? error : null;
            }

            if (IsLatestRequest(request, lease))
                Replace(Mixes, mixes.Take(6).Select(mix => new CollectionViewModel(
                    mix.Title,
                    mix.Subtitle,
                    mix.ItemCount,
                    _openCollection,
                    _playCollection,
                    mix: mix,
                    playlist: null,
                    album: null,
                    coverUrl: null,
                    artistName: null)));

            return null;
        }

        public async Task<IReadOnlyList<Exception>> LoadListeningDataAsync(HomeLoadRequest request, SessionLease lease)
        {
            var errors = new List<Exception>(2);
            if (_api == null || !IsCurrentViewer(request, lease))
                return errors;

            if (IsLatestRequest(request, lease))
                SetListeningStatsAvailable(isAvailable: false);

            var historyResult = await TryLoadAsync(
                () => _api.Listening.GetListeningHistoryAsync(request.UserId, lease.Token),
                lease.Token);
            if (!IsCurrentViewer(request, lease))
                return errors;

            if (historyResult.Error == null)
            {
                if (IsLatestRequest(request, lease))
                    Replace(RecentTracks, historyResult.Value!.Take(10).Select(_createTrack));
            }
            else
                errors.Add(historyResult.Error);

            var statsResult = await TryLoadAsync(
                () => _api.Listening.GetListeningStatsAsync(request.UserId, lease.Token),
                lease.Token);
            if (!IsCurrentViewer(request, lease))
                return errors;

            if (statsResult.Error == null)
            {
                if (IsLatestRequest(request, lease))
                {
                    ListeningTracksThisWeek = statsResult.Value!.TracksThisWeek;
                    ListeningSecondsThisWeek = statsResult.Value.SecondsThisWeek;
                    ListeningStreakDays = statsResult.Value.StreakDays;
                    SetListeningStatsAvailable(isAvailable: true);

                    OnPropertyChanged(nameof(ListeningTracksThisWeek));
                    OnPropertyChanged(nameof(ListeningSecondsThisWeek));
                    OnPropertyChanged(nameof(ListeningStreakDays));
                    OnPropertyChanged(nameof(ListeningTimeThisWeekText));
                    NotifyPresentation();
                }
            }
            else
                errors.Add(statsResult.Error);

            return errors;
        }

        bool IsLatestRequest(HomeLoadRequest request, SessionLease lease) =>
            request.RequestId == Volatile.Read(ref _requestId) && IsCurrentViewer(request, lease);

        static bool IsCurrentViewer(HomeLoadRequest request, SessionLease lease) =>
            request.SessionGeneration == lease.Generation && request.UserId == lease.UserId && lease.IsCurrent;

        void SetListeningStatsAvailable(bool isAvailable)
        {
            if (_hasListeningStats == isAvailable)
                return;

            _hasListeningStats = isAvailable;
            OnPropertyChanged(nameof(HasListeningStats));
            NotifyPresentation();
        }

        void NotifyPresentation()
        {
            OnPropertyChanged(nameof(HasHomeContent));
            OnPropertyChanged(nameof(HasMixes));
            OnPropertyChanged(nameof(HomeNewSongsText));
            OnPropertyChanged(nameof(HomeListeningTimeText));
            OnPropertyChanged(nameof(HomeStreakText));
            ListenNowCommand.NotifyCanExecuteChanged();
        }

        async Task ListenNowAsync()
        {
            if (RecentTracks.Count > 0)
            {
                if (_hasRemotePlayback && _session.CurrentUser != null)
                    await _startRemotePlayback(
                        new SelectionPlaybackContext(RecentTracks.Select(track => track.Id).ToArray()),
                        new BeginningPlaybackStart());
                else
                    await _playTracks(RecentTracks.ToArray());
                return;
            }

            var mix = Mixes.FirstOrDefault(collection => collection.Mix?.ItemCount > 0);
            if (mix != null)
                await _playCollection(mix);
        }

        static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> values)
        {
            target.Clear();
            foreach (var item in values)
                target.Add(item);
        }

        static void Clear<T>(ObservableCollection<T> target) => target.Clear();

        static async Task<(T? Value, Exception? Error)> TryLoadAsync<T>(
            Func<Task<T>> action,
            CancellationToken cancellationToken)
        {
            try
            {
                return (await action(), null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                return (default, error);
            }
        }
    }
}
