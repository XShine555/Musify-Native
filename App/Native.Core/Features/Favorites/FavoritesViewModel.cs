using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Core.Features.Favorites
{
    /// <summary>The liked-songs list with its search filter. Row numbers follow the filtered order.</summary>
    public sealed class FavoritesViewModel : ObservableObject, IDisposable
    {
        private readonly LibraryViewModel _library;

        private string _searchText = string.Empty;

        public FavoritesViewModel(LibraryViewModel library)
        {
            _library = library;
            _library.FavoriteTracks.CollectionChanged += OnFavoritesChanged;
            Refresh();
        }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                    Refresh();
            }
        }

        public void Dispose() => _library.FavoriteTracks.CollectionChanged -= OnFavoritesChanged;

        private void OnFavoritesChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => Refresh();

        private void Refresh()
        {
            var query = SearchText.Trim();
            var tracks = _library.FavoriteTracks.Where(track =>
                string.IsNullOrEmpty(query) ||
                ($"{track.Title} {track.ArtistName}").Contains(query, StringComparison.OrdinalIgnoreCase));

            DisplayedTracks.Clear();
            foreach (var track in tracks)
            {
                track.RowNumber = DisplayedTracks.Count + 1;
                DisplayedTracks.Add(track);
            }
        }
    }
}
