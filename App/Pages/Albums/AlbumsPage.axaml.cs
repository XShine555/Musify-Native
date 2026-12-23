using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Pages.Albums;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.Tracks;

namespace Musify.Native.Pages.Albums
{
    public partial class AlbumsPage : View<MusifyViewModel>
    {
        readonly BackgroundWork _background;

        readonly MusicMenuItemFactory _items;

        ContextMenu? _activeAlbumMenu;

        Button? _activeAlbumCard;

        TopLevel? _albumMenuOwner;

        TopLevel? _albumMenuPopup;

        public AlbumsPage(BackgroundWork background)
        {
            _background = background;
            _items = new MusicMenuItemFactory(this);
            InitializeComponent();
            DetachedFromVisualTree += (_, _) => _activeAlbumMenu?.Close();
        }

        AlbumsViewModel? AlbumsModel => ViewModel?.Albums;

        void OnAlbumCardClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is not Button card || card.DataContext is not CollectionViewModel collection || AlbumsModel == null)
                return;

            var album = collection.Album;
            if (album == null)
                return;

            _activeAlbumMenu?.Close();

            var playlistPicker = CreatePlaylistPicker(album);
            MenuItem[] items =
            [
                _items.CreateUnavailable(UiText.PlayNext, "QueuePlayNext"),
                _items.CreateUnavailable(UiText.AddToQueue, "QueueAdd"),
                playlistPicker
            ];
            if (ViewportClasses.IsPhone(card))
            {
                OptionSheet.ShowMenuItems(card, collection.Title, items);
                return;
            }

            var contextMenu = new ContextMenu
            {
                Classes = { "musify-album-context" },
                Placement = PlacementMode.Pointer
            };
            foreach (var item in items)
                contextMenu.Items.Add(item);

            MenuExitMotion.Attach(contextMenu);

            playlistPicker.PropertyChanged += OnPlaylistMenuPropertyChanged;

            card.ContextMenu = contextMenu;
            _activeAlbumMenu = contextMenu;
            _activeAlbumCard = card;
            _albumMenuOwner = TopLevel.GetTopLevel(card);

            contextMenu.AddHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown, RoutingStrategies.Tunnel);
            _albumMenuOwner?.AddHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown, RoutingStrategies.Tunnel);
            contextMenu.Closed += OnAlbumMenuClosed;

            contextMenu.Open(card);
            _albumMenuPopup = TopLevel.GetTopLevel(contextMenu);
            _albumMenuPopup?.AddHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown, RoutingStrategies.Tunnel);

            Dispatcher.UIThread.Post(() =>
            {
                if (!contextMenu.IsOpen)
                    return;
                contextMenu.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsEnabled)?.Focus();
            }, DispatcherPriority.Input);
        }

        void OnAlbumMenuKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            var menu = _activeAlbumMenu;
            if (menu == null || !menu.IsOpen || eventArgs.Handled || eventArgs.Key != Key.Escape)
                return;

            var openSubmenu = GetMenuItems(menu.Items).FirstOrDefault(item => item.IsSubMenuOpen);
            if (openSubmenu != null)
            {
                openSubmenu.IsSubMenuOpen = false;
                openSubmenu.Focus();
            }
            else
            {
                var card = _activeAlbumCard;
                menu.Close();
                card?.Focus();
            }

            eventArgs.Handled = true;
        }

        void OnAlbumMenuClosed(object? sender, EventArgs eventArgs)
        {
            if (sender is not ContextMenu menu)
                return;

            foreach (var item in GetMenuItems(menu.Items))
                item.PropertyChanged -= OnPlaylistMenuPropertyChanged;
            menu.RemoveHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown);
            menu.Closed -= OnAlbumMenuClosed;
            _albumMenuOwner?.RemoveHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown);
            _albumMenuPopup?.RemoveHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown);

            if (!ReferenceEquals(_activeAlbumMenu, menu))
                return;

            _activeAlbumMenu = null;
            _activeAlbumCard = null;
            _albumMenuOwner = null;
            _albumMenuPopup = null;
        }

        void OnPlaylistMenuPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs eventArgs)
        {
            if (sender is not MenuItem item
                || !item.IsSubMenuOpen
                || eventArgs.Property != MenuItem.IsSubMenuOpenProperty)
                return;

            Dispatcher.UIThread.Post(() =>
            {
                if (!item.IsSubMenuOpen)
                    return;

                var popup = item.GetVisualDescendants().OfType<Popup>().FirstOrDefault(candidate => candidate.IsOpen);
                if (popup?.Child is Border surface)
                    surface.Classes.Add("musify-album-playlist-submenu-surface");
            }, DispatcherPriority.Input);
        }

        static IEnumerable<MenuItem> GetMenuItems(IEnumerable items)
        {
            foreach (var item in items.OfType<MenuItem>())
            {
                yield return item;
                foreach (var nested in GetMenuItems(item.Items))
                    yield return nested;
            }
        }

        MenuItem CreatePlaylistPicker(Album album)
        {
            var playlists = AlbumsModel?.PlaylistTargets() ?? [];

            return _items.CreateSubmenu(
                UiText.AddAlbumToPlaylist,
                playlists
                    .Select(playlist => _items.CreatePlaylist(
                        playlist.Name,
                        () => _background.Run(
                            token => AddAlbumToPlaylistAsync(album.Id, playlist.Id, token),
                            "Add album to playlist")))
                    .ToArray());
        }

        async Task AddAlbumToPlaylistAsync(Guid albumId, Guid playlistId, CancellationToken cancellationToken)
        {
            if (AlbumsModel != null)
                await AlbumsModel.AddAlbumToPlaylistAsync(albumId, playlistId, cancellationToken);
        }

        void OnAlbumCardKeyDown(object? sender, KeyEventArgs eventArgs)
        {
            if (eventArgs.Key != Key.Apps
                && (eventArgs.Key != Key.F10 || !eventArgs.KeyModifiers.HasFlag(KeyModifiers.Shift)))
                return;

            eventArgs.Handled = true;
            OnAlbumCardClicked(sender, new RoutedEventArgs());
        }

        void OnAlbumCardContextRequested(object? sender, ContextRequestedEventArgs eventArgs)
        {
            if (sender is not Button)
                return;

            eventArgs.Handled = true;
            OnAlbumCardClicked(sender, new RoutedEventArgs());
        }
    }
}
