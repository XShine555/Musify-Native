using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Albums
{
    public sealed class AlbumsViewModel : ObservableObject
    {
        readonly LibraryCatalog _catalog;

        readonly PlaylistAccess _access;

        readonly LibraryEdits _edits;

        public AlbumsViewModel(
            LibraryCatalog catalog,
            PlaylistAccess access,
            LibraryEdits edits,
            AlbumEditorViewModel albumEditor)
        {
            _catalog = catalog;
            _access = access;
            _edits = edits;
            CreateAlbumCommand = albumEditor.CreateCommand;

            _catalog.PropertyChanged += OnCatalogPropertyChanged;
            _edits.PropertyChanged += OnEditsPropertyChanged;
            ContentLoad.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        }

        public PendingLoad ContentLoad => _catalog.ContentLoad;

        public IRelayCommand CreateAlbumCommand { get; }

        public string ActionMessage => _edits.AlbumActionMessage;

        public ObservableCollection<CollectionViewModel> Items => _catalog.Albums;

        public bool HasAlbums => _catalog.HasAlbums;

        public bool IsEmpty => !HasAlbums && !ContentLoad.IsPending;

        public IReadOnlyList<AlbumPlaylistTarget> PlaylistTargets() => _catalog.Playlists
            .Select(item => item.Playlist)
            .OfType<Playlist>()
            .Where(_access.CanEdit)
            .Select(playlist => new AlbumPlaylistTarget(playlist.Id, playlist.Name))
            .ToArray();

        public Task AddAlbumToPlaylistAsync(Guid albumId, Guid playlistId, CancellationToken cancellationToken) =>
            _edits.AddAlbumToPlaylistAsync(albumId, playlistId, cancellationToken: cancellationToken);

        void OnCatalogPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(LibraryCatalog.HasAlbums))
            {
                OnPropertyChanged(nameof(HasAlbums));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }

        void OnEditsPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(LibraryEdits.AlbumActionMessage))
                OnPropertyChanged(nameof(ActionMessage));
        }
    }
}
