using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Features.Library;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Features.Albums
{
    /// <summary>The albums page state: the album cards, and the playlists an album can be added to.</summary>
    public sealed class AlbumsViewModel : ObservableObject
    {
        readonly LibraryViewModel _library;

        public AlbumsViewModel(LibraryViewModel library)
        {
            _library = library;
            _library.PropertyChanged += OnLibraryPropertyChanged;
        }

        public ObservableCollection<CollectionViewModel> Items => _library.Albums;

        /// <summary>True when the library has albums. Raised when the library snapshot changes the album list.</summary>
        public bool HasAlbums => _library.HasAlbums;

        /// <summary>The playlists in the library, in library order. Read when the album menu opens.</summary>
        public IReadOnlyList<AlbumPlaylistTarget> PlaylistTargets() => _library.Playlists
            .Select(item => item.Playlist)
            .OfType<Playlist>()
            .Select(playlist => new AlbumPlaylistTarget(playlist.Id, playlist.Name))
            .ToArray();

        public Task AddAlbumToPlaylistAsync(Guid albumId, Guid playlistId) =>
            _library.AddAlbumToPlaylistAsync(albumId, playlistId, token: CancellationToken.None);

        void OnLibraryPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(LibraryViewModel.HasAlbums))
                OnPropertyChanged(nameof(HasAlbums));
        }
    }
}
