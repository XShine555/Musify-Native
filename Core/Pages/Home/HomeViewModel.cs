using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Mixes;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Home
{
    public sealed class HomeViewModel : ObservableObject
    {
        const int HomePlaylistCount = 3;

        readonly IMusifyApi _api;

        readonly ITrackViewModelFactory _trackFactory;

        readonly LibraryViewModel _library;

        readonly SessionState _session;

        readonly ILoadingScope _loading;

        bool _hasListeningStats;

        int _requestId;

        public HomeViewModel(
            IMusifyApi api,
            ITrackViewModelFactory trackFactory,
            LibraryViewModel library,
            SessionState session,
            ILoadingScope loading,
            PlayBackSources sources)
        {
            _api = api;
            _trackFactory = trackFactory;
            _library = library;
            _session = session;
            _loading = loading;
            sources.Register(RecentTracks);

            SignInCommand = new RelayCommand(
                () => SignInRequested?.Invoke(),
                () => !_loading.IsLoading && _session.IsConfigured);
            loading.LoadingChanged += SignInCommand.NotifyCanExecuteChanged;
            library.PlaylistsChanged += ShowLibraryPlaylists;
            ShowLibraryPlaylists();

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
            ContentLoad.PropertyChanged += (_, _) => NotifyPresentation();
        }

        public event Action? SignInRequested;

        public PendingLoad ContentLoad { get; } = new PendingLoad();

        public bool ShowsHeroContent => HasHomeContent || ContentLoad.IsPending;

        public bool ShowsRecentTracks => HasRecentTracks && !ContentLoad.IsPending;

        public bool ShowsMixes => HasMixes && !ContentLoad.IsPending;

        public bool ShowsHomePlaylists => HasHomePlaylists && !ContentLoad.IsPending;

        public bool ShowsEmptyState => !HasHomeContent && !ContentLoad.IsPending;

        public BatchedObservableCollection<TrackViewModel> RecentTracks { get; } = [];

        public BatchedObservableCollection<CollectionViewModel> HomePlaylists { get; } = [];

        public BatchedObservableCollection<CollectionViewModel> Mixes { get; } = [];

        public int ListeningTracksThisWeek { get; private set; }

        public int ListeningSecondsThisWeek { get; private set; }

        public int ListeningStreakDays { get; private set; }

        public bool HasListeningStats => _hasListeningStats;

        public bool HasHomeContent => RecentTracks.Count > 0 || Mixes.Count > 0 || HomePlaylists.Count > 0;

        public bool HasHomePlaylists => HomePlaylists.Count > 0;

        public bool HasMixes => Mixes.Count > 0;

        public string EmptyStateTitle => IsAnonymousHome ? UiText.HomeSignedOutEmptyTitle : UiText.HomeEmptyTitle;

        public string EmptyStateDescription =>
            IsAnonymousHome ? UiText.HomeSignedOutEmptyDescription : UiText.HomeEmptyDescription;

        public string? EmptyStateActionLabel => IsAnonymousHome ? UiText.SignIn : null;

        public ICommand? EmptyStateActionCommand => IsAnonymousHome ? SignInCommand : null;

        public bool HasRecentTracks => RecentTracks.Count > 0;

        public bool IsAnonymousHome => _session.CurrentUser == null;

        public string HomeNewSongsText => HasHomeContent && HasListeningStats
            ? ListeningTracksThisWeek.ToString(CultureInfo.CurrentCulture)
            : "0";

        public string HomeListeningTimeText =>
            DurationFormatter.HoursAndMinutes(HasHomeContent && HasListeningStats ? ListeningSecondsThisWeek : 0);

        public string HomeStreakText =>
            UiTextFormatter.Format(UiText.StreakDaysFormat, HasHomeContent && HasListeningStats ? ListeningStreakDays : 0);

        public RelayCommand SignInCommand { get; }

        public HomeLoadRequest BeginLoad(SessionLease lease)
        {
            var userId = lease.UserId;

            if (userId == null)
                throw new SignInRequiredException();
            lease.ThrowIfStale();

            return new HomeLoadRequest(Interlocked.Increment(ref _requestId), userId, lease.Generation);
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

        void ShowLibraryPlaylists() => HomePlaylists.ReplaceAll(_library.Playlists.Take(HomePlaylistCount));

        public void ClearForAnonymousInitialization()
        {
            InvalidatePendingRequests();
            Mixes.Clear();
            SetListeningStatsAvailable(isAvailable: false);
        }

        public void ClearForViewerChange()
        {
            InvalidatePendingRequests();
            RecentTracks.Clear();
            Mixes.Clear();
            HomePlaylists.Clear();

            ListeningTracksThisWeek = 0;
            ListeningSecondsThisWeek = 0;
            ListeningStreakDays = 0;

            OnPropertyChanged(nameof(ListeningTracksThisWeek));
            OnPropertyChanged(nameof(ListeningSecondsThisWeek));
            OnPropertyChanged(nameof(ListeningStreakDays));
            SetListeningStatsAvailable(isAvailable: false);
        }

        public async Task<Exception?> LoadMixesAsync(HomeLoadRequest request, SessionLease lease)
        {
            if (!IsCurrentViewer(request, lease))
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
                Mixes.ReplaceAll(mixes.Take(6).Select(mix => new CollectionViewModel(
                    mix.Title,
                    mix.Subtitle,
                    mix.ItemCount,
                    _library,
                    mix: mix,
                    playlist: null,
                    album: null,
                    cover: CreateMixCover(mix),
                    artistName: null)));

            return null;
        }

        public async Task<IReadOnlyList<Exception>> LoadListeningDataAsync(HomeLoadRequest request, SessionLease lease)
        {
            var errors = new List<Exception>(2);
            if (!IsCurrentViewer(request, lease))
                return errors;

            if (IsLatestRequest(request, lease))
                SetListeningStatsAvailable(isAvailable: false);

            var historyResult = await TryLoadAsync(
                () => _api.Listening.GetListeningHistoryAsync(request.UserId, lease.Token),
                lease.Token);
            if (!IsCurrentViewer(request, lease))
                return errors;

            if (historyResult.Error != null)
                errors.Add(historyResult.Error);
            else if (historyResult.Value != null && IsLatestRequest(request, lease))
                RecentTracks.ReplaceAll(historyResult.Value.Take(10).Select(_trackFactory.CreateTrack));

            var statsResult = await TryLoadAsync(
                () => _api.Listening.GetListeningStatsAsync(request.UserId, lease.Token),
                lease.Token);
            if (!IsCurrentViewer(request, lease))
                return errors;

            if (statsResult.Error != null)
            {
                errors.Add(statsResult.Error);
                return errors;
            }

            if (statsResult.Value != null && IsLatestRequest(request, lease))
            {
                ListeningTracksThisWeek = statsResult.Value.TracksThisWeek;
                ListeningSecondsThisWeek = statsResult.Value.SecondsThisWeek;
                ListeningStreakDays = statsResult.Value.StreakDays;
                SetListeningStatsAvailable(isAvailable: true);

                OnPropertyChanged(nameof(ListeningTracksThisWeek));
                OnPropertyChanged(nameof(ListeningSecondsThisWeek));
                OnPropertyChanged(nameof(ListeningStreakDays));
                NotifyPresentation();
            }

            return errors;
        }

        bool IsLatestRequest(HomeLoadRequest request, SessionLease lease) =>
            request.RequestId == Volatile.Read(ref _requestId) && IsCurrentViewer(request, lease);

        static bool IsCurrentViewer(HomeLoadRequest request, SessionLease lease) =>
            request.SessionGeneration == lease.Generation && request.UserId == lease.UserId && lease.IsCurrent;

        CoverSource? CreateMixCover(Mix mix)
        {
            if (mix.Items.Count == 0)
                return null;

            var first = mix.Items[0];

            return CoverSource.Versioned(
                size => _api.Tracks.GetTrackCoverUri(first.TrackId, size),
                updatedAt: null,
                imageKey: null);
        }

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
            OnPropertyChanged(nameof(ShowsHeroContent));
            OnPropertyChanged(nameof(HasMixes));
            OnPropertyChanged(nameof(ShowsRecentTracks));
            OnPropertyChanged(nameof(ShowsMixes));
            OnPropertyChanged(nameof(ShowsHomePlaylists));
            OnPropertyChanged(nameof(ShowsEmptyState));
            OnPropertyChanged(nameof(HomeNewSongsText));
            OnPropertyChanged(nameof(HomeListeningTimeText));
            OnPropertyChanged(nameof(HomeStreakText));
        }

        static async Task<HomeLoadResult<T>> TryLoadAsync<T>(
            Func<Task<T>> action,
            CancellationToken cancellationToken)
        {
            try
            {
                return new HomeLoadResult<T>(await action(), null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                return new HomeLoadResult<T>(default, error);
            }
        }
    }
}
