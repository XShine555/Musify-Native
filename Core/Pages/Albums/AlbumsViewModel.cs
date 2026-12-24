using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Albums
{
    public sealed class AlbumsViewModel : ObservableObject
    {
        readonly LibraryCatalog _catalog;

        readonly PlaylistAccess _access;

        readonly LibraryEdits _edits;

        readonly BackgroundWork _background;

        public AlbumsViewModel(
            LibraryCatalog catalog,
            PlaylistAccess access,
            LibraryEdits edits,
            AlbumEditorViewModel albumEditor,
            BackgroundWork background)
        {
            _catalog = catalog;
            _access = access;
            _edits = edits;
            _background = background;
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

        public IReadOnlyList<MenuAction> BuildActions(Album album) =>
        [
            MenuAction.Unavailable(UiText.PlayNext, IconKind.QueuePlayNext),
            MenuAction.Unavailable(UiText.AddToQueue, IconKind.QueueAdd),
            MenuAction.Submenu(
                UiText.AddAlbumToPlaylist,
                IconKind.Unknown,
                _catalog.Playlists
                    .Select(item => item.Playlist)
                    .OfType<Playlist>()
                    .Where(_access.CanEdit)
                    .Select(playlist => MenuAction.Create(
                        playlist.Name,
                        IconKind.Unknown,
                        isEnabled: true,
                        () => _background.Run(
                            token => _edits.AddAlbumToPlaylistAsync(album.Id, playlist.Id, token),
                            "Add album to playlist")))
                    .ToArray())
        ];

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
