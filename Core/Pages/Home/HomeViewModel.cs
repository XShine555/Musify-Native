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
using Musify.Native.Core.Models.Users;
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

        const int HomeMixCount = 6;

        const int RecentTrackCount = 10;

        readonly IMusifyApi _api;

        readonly ITrackViewModelFactory _trackFactory;

        readonly LibraryCatalog _catalog;

        readonly ICollectionActions _collectionActions;

        readonly SessionState _session;

        readonly ILoadingScope _loading;

        bool _hasListeningStats;

        readonly LatestRequest _request;

        public HomeViewModel(
            IMusifyApi api,
            ITrackViewModelFactory trackFactory,
            LibraryCatalog catalog,
            ICollectionActions collectionActions,
            SessionState session,
            ILoadingScope loading,
            PlayBackSources sources,
            TimeProvider time)
        {
            _api = api;
            _trackFactory = trackFactory;
            _catalog = catalog;
            _collectionActions = collectionActions;
            _session = session;
            _loading = loading;
            _request = new LatestRequest(session, time);
            sources.Register(PlayBackSourceKind.SingleTracks, RecentTracks);

            SignInCommand = new RelayCommand(
                () => SignInRequested?.Invoke(),
                () => !_loading.IsLoading && _session.IsConfigured);
            loading.LoadingChanged += SignInCommand.NotifyCanExecuteChanged;
            catalog.PlaylistsChanged += ShowLibraryPlaylists;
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

        public void InvalidatePendingRequests() => _request.Cancel();

        public void NotifyAccountStateChanged()
        {
            OnPropertyChanged(nameof(IsAnonymousHome));
            OnPropertyChanged(nameof(EmptyStateTitle));
            OnPropertyChanged(nameof(EmptyStateDescription));
            OnPropertyChanged(nameof(EmptyStateActionLabel));
            OnPropertyChanged(nameof(EmptyStateActionCommand));
        }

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

        public async Task<IReadOnlyList<Exception>> LoadAsync(CancellationToken cancellationToken)
        {
            Exception?[] errors = [];

            var result = await _request.RunAsync(
                async (lease, token) =>
                {
                    var userId = lease.UserId ?? throw new SignInRequiredException();
                    SetListeningStatsAvailable(isAvailable: false);

                    errors = await Task.WhenAll(
                        LoadPartAsync(() => _api.Listening.GetMixesAsync(token), ShowMixes, token),
                        LoadPartAsync(
                            () => _api.Listening.GetListeningHistoryAsync(userId, token), ShowRecentTracks, token),
                        LoadPartAsync(
                            () => _api.Listening.GetListeningStatsAsync(userId, token), ShowListeningStats, token));
                },
                TimeSpan.Zero,
                cancellationToken);

            return result.Error == null ? errors.OfType<Exception>().ToArray() : [result.Error];
        }

        void ShowLibraryPlaylists() => HomePlaylists.ReplaceAll(_catalog.Playlists.Take(HomePlaylistCount));

        static async Task<Exception?> LoadPartAsync<T>(
            Func<Task<T>> fetch,
            Action<T> show,
            CancellationToken cancellationToken)
        {
            try
            {
                var result = await fetch();
                cancellationToken.ThrowIfCancellationRequested();
                show(result);

                return null;
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested)
            {
                return error;
            }
        }

        void ShowMixes(IReadOnlyList<Mix> mixes) =>
            Mixes.ReplaceAll(mixes.Take(HomeMixCount).Select(mix => new CollectionViewModel(
                MixText.Title(mix),
                MixText.Subtitle(mix),
                mix.ItemCount,
                _collectionActions,
                mix: mix,
                playlist: null,
                album: null,
                cover: CreateMixCover(mix),
                artistName: null)));

        void ShowRecentTracks(IReadOnlyList<Track> tracks) =>
            RecentTracks.ReplaceAll(tracks.Take(RecentTrackCount).Select(_trackFactory.CreateTrack));

        void ShowListeningStats(ListeningStats stats)
        {
            ListeningTracksThisWeek = stats.TracksThisWeek;
            ListeningSecondsThisWeek = stats.SecondsThisWeek;
            ListeningStreakDays = stats.StreakDays;
            SetListeningStatsAvailable(isAvailable: true);

            OnPropertyChanged(nameof(ListeningTracksThisWeek));
            OnPropertyChanged(nameof(ListeningSecondsThisWeek));
            OnPropertyChanged(nameof(ListeningStreakDays));
            NotifyPresentation();
        }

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
    }
}
