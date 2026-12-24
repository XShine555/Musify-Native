using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class LibraryViewModel : ObservableObject
    {
        readonly LibraryCatalog _catalog;

        readonly PlaylistEditorViewModel _playlistEditor;

        readonly SessionState _session;

        public LibraryViewModel(LibraryCatalog catalog, PlaylistEditorViewModel playlistEditor, SessionState session)
        {
            _catalog = catalog;
            _playlistEditor = playlistEditor;
            _session = session;

            _catalog.PropertyChanged += OnCatalogPropertyChanged;
            _catalog.SessionChanged += () => OnPropertyChanged(nameof(ShowsPlaylistLinks));
            ContentLoad.PropertyChanged += (_, _) => OnPropertyChanged(nameof(ShowsEmptyPlaylists));
        }

        public PendingLoad ContentLoad => _catalog.ContentLoad;

        public ObservableCollection<CollectionViewModel> Playlists => _catalog.Playlists;

        public bool HasPlaylists => _catalog.HasPlaylists;

        public bool ShowsEmptyPlaylists => !HasPlaylists && !ContentLoad.IsPending;

        public bool ShowsPlaylistLinks => _session.IsSignedIn && HasPlaylists;

        public IRelayCommand CreatePlaylistCommand => _playlistEditor.CreateCommand;

        void OnCatalogPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName != nameof(LibraryCatalog.HasPlaylists))
                return;

            OnPropertyChanged(nameof(HasPlaylists));
            OnPropertyChanged(nameof(ShowsEmptyPlaylists));
            OnPropertyChanged(nameof(ShowsPlaylistLinks));
        }
    }
}
