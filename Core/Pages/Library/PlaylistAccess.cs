using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class PlaylistAccess : ObservableObject
    {
        readonly SessionState _session;

        readonly LibraryCatalog _catalog;

        readonly CollectionBrowser _browser;

        public PlaylistAccess(SessionState session, LibraryCatalog catalog, CollectionBrowser browser)
        {
            _session = session;
            _catalog = catalog;
            _browser = browser;

            _catalog.SessionChanged += NotifySelectedChanged;
            _browser.PropertyChanged += OnBrowserPropertyChanged;
        }

        public bool CanManageSelected => CanEdit(_browser.Selected?.Playlist);

        public bool CanDeleteSelected => CanDelete(_browser.Selected?.Playlist);

        public bool CanLeaveSelected => CanLeave(_browser.Selected?.Playlist);

        public bool CanEdit(Playlist? playlist) =>
            _session.IsSignedIn
            && playlist != null
            && _catalog.Playlists.Any(
                item => item.Playlist?.Id == playlist.Id && item.Playlist.Role != ResourceRole.None);

        public bool CanDelete(Playlist? playlist) =>
            CanEdit(playlist) && playlist?.Role != ResourceRole.CoAuthor;

        public bool CanLeave(Playlist? playlist) =>
            CanEdit(playlist) && playlist?.Role == ResourceRole.CoAuthor;

        void OnBrowserPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(CollectionBrowser.Selected))
                NotifySelectedChanged();
        }

        void NotifySelectedChanged()
        {
            OnPropertyChanged(nameof(CanManageSelected));
            OnPropertyChanged(nameof(CanDeleteSelected));
            OnPropertyChanged(nameof(CanLeaveSelected));
        }
    }
}
