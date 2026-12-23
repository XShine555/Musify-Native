using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Albums
{
    public sealed class AlbumsViewModel : ObservableObject
    {
        readonly LibraryViewModel _library;

        public AlbumsViewModel(LibraryViewModel library)
        {
            _library = library;
            _library.PropertyChanged += OnLibraryPropertyChanged;
            _library.ContentLoad.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        }

        public ObservableCollection<CollectionViewModel> Items => _library.Albums;

        public bool HasAlbums => _library.HasAlbums;

        public bool IsEmpty => !HasAlbums && !_library.ContentLoad.IsPending;

        public IReadOnlyList<AlbumPlaylistTarget> PlaylistTargets() => _library.Playlists
            .Select(item => item.Playlist)
            .OfType<Playlist>()
            .Where(_library.CanEditPlaylist)
            .Select(playlist => new AlbumPlaylistTarget(playlist.Id, playlist.Name))
            .ToArray();

        public Task AddAlbumToPlaylistAsync(Guid albumId, Guid playlistId, CancellationToken cancellationToken) =>
            _library.Edits.AddAlbumToPlaylistAsync(albumId, playlistId, cancellationToken: cancellationToken);

        void OnLibraryPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(LibraryViewModel.HasAlbums))
            {
                OnPropertyChanged(nameof(HasAlbums));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }
}
