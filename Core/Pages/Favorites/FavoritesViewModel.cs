using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Favorites
{
    public sealed class FavoritesViewModel : ObservableObject, IDisposable
    {
        readonly LibraryCatalog _catalog;

        readonly ILibraryPlayBack _playBack;

        readonly SearchDebouncer _searchDebouncer;

        string _searchText = string.Empty;

        public FavoritesViewModel(
            LibraryCatalog catalog,
            ILibraryPlayBack playBack,
            SearchDebouncerFactory debouncers)
        {
            _catalog = catalog;
            _playBack = playBack;
            _searchDebouncer = debouncers.Create(SearchDebouncer.SearchDelay, ShowMatches);
            PlayCommand = new AsyncRelayCommand(PlayAsync, () => HasTracks);
            _catalog.FavoritesChanged += Refresh;
            ContentLoad.PropertyChanged += OnContentLoadChanged;
            Refresh();
        }

        public PendingLoad ContentLoad => _catalog.ContentLoad;

        public bool HasTracks => _catalog.HasFavoriteTracks;

        public bool ShowsEmptyState => !HasTracks && !ContentLoad.IsPending;

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public IAsyncRelayCommand PlayCommand { get; }

        public int TrackCount => _catalog.FavoriteTracks.Count;

        public string DurationText => DurationFormatter.MinutesAndSeconds(TotalSeconds);

        public string MetadataText
        {
            get
            {
                var songs = UiTextFormatter.Count(TrackCount, UiText.SongCountSingularFormat, UiText.SongCountFormat);
                if (TrackCount == 0)
                    return songs;

                var duration = DurationFormatter.MinutesAndSecondsWithoutPadding(TotalSeconds);

                return UiTextFormatter.Format(UiText.MetadataTripleFormat, songs, duration, UiText.Public);
            }
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                    _searchDebouncer.Request();
            }
        }

        double TotalSeconds => _catalog.FavoriteTracks.Sum(track => Math.Max(0, track.Track.Duration));

        public void Dispose()
        {
            _catalog.FavoritesChanged -= Refresh;
            ContentLoad.PropertyChanged -= OnContentLoadChanged;
            _searchDebouncer.Dispose();
        }

        Task PlayAsync(CancellationToken cancellationToken) => _playBack.StartRemotePlayBackAsync(
            new FavoritesPlayBackContext(),
            new BeginningPlayBackStart(),
            cancellationToken);

        void Refresh()
        {
            ShowMatches();
            OnPropertyChanged(nameof(HasTracks));
            OnPropertyChanged(nameof(ShowsEmptyState));
            OnPropertyChanged(nameof(TrackCount));
            OnPropertyChanged(nameof(DurationText));
            OnPropertyChanged(nameof(MetadataText));
            PlayCommand.NotifyCanExecuteChanged();
        }

        void OnContentLoadChanged(object? sender, PropertyChangedEventArgs eventArgs) =>
            OnPropertyChanged(nameof(ShowsEmptyState));

        void ShowMatches() => DisplayedTracks.ShowMatches(_catalog.FavoriteTracks, SearchText);
    }
}
