using System.Collections.ObjectModel;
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
        readonly LibraryViewModel _library;

        readonly ILibraryPlayBack _playBack;

        readonly SearchDebouncer _searchDebouncer;

        string _searchText = string.Empty;

        public FavoritesViewModel(LibraryViewModel library, ILibraryPlayBack playBack)
        {
            _library = library;
            _playBack = playBack;
            _searchDebouncer = library.CreateSearchDebouncer(SearchDebouncer.SearchDelay, ShowMatches);
            PlayCommand = new AsyncRelayCommand(PlayAsync, () => _library.HasFavoriteTracks);
            _library.FavoritesChanged += Refresh;
            Refresh();
        }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public IAsyncRelayCommand PlayCommand { get; }

        public int TrackCount => _library.FavoriteTracks.Count;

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

        double TotalSeconds => _library.FavoriteTracks.Sum(track => Math.Max(0, track.Track.Duration));

        public void Dispose()
        {
            _library.FavoritesChanged -= Refresh;
            _searchDebouncer.Dispose();
        }

        Task PlayAsync(CancellationToken cancellationToken) => _playBack.UsesRemoteQueue
            ? _playBack.StartRemotePlayBackAsync(
                new FavoritesPlayBackContext(),
                new BeginningPlayBackStart(),
                cancellationToken)
            : _playBack.PlayTracksAsync(_library.FavoriteTracks.ToArray(), cancellationToken);

        void Refresh()
        {
            ShowMatches();
            OnPropertyChanged(nameof(TrackCount));
            OnPropertyChanged(nameof(DurationText));
            OnPropertyChanged(nameof(MetadataText));
            PlayCommand.NotifyCanExecuteChanged();
        }

        void ShowMatches() => DisplayedTracks.ShowMatches(_library.FavoriteTracks, SearchText);
    }
}
