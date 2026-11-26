using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Favorites
{
    public sealed class FavoritesViewModel : ObservableObject, IDisposable
    {
        readonly LibraryViewModel _library;

        readonly SearchDebouncer _searchDebouncer;

        string _searchText = string.Empty;

        public FavoritesViewModel(LibraryViewModel library)
        {
            _library = library;
            _searchDebouncer = library.CreateSearchDebouncer(Refresh);
            _library.FavoritesChanged += Refresh;
            Refresh();
        }

        public ObservableCollection<TrackViewModel> DisplayedTracks { get; } = [];

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                    _searchDebouncer.Request();
            }
        }

        public void Dispose()
        {
            _library.FavoritesChanged -= Refresh;
            _searchDebouncer.Dispose();
        }

        void Refresh()
        {
            var query = SearchText.Trim();
            var tracks = _library.FavoriteTracks.Where(track =>
                string.IsNullOrEmpty(query) ||
                ($"{track.Title} {track.ArtistName}").Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();

            DisplayedTracks.Reconcile(tracks);

            for (var index = 0; index < DisplayedTracks.Count; index++)
                DisplayedTracks[index].RowNumber = index + 1;
        }
    }
}
