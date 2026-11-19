using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native.Core.Features.Albums;
using Native.Core.Models.Albums;
using Native.Core.Shared;
using Native.Core.ViewModels;
using Native.Shared.Components;

namespace Native.Features.Albums
{
    public partial class AlbumsPage : UserControl
    {
        ContextMenu? _activeAlbumMenu;

        Button? _activeAlbumCard;

        TopLevel? _albumMenuOwner;

        TopLevel? _albumMenuPopup;

        public AlbumsPage()
        {
            InitializeComponent();
            DetachedFromVisualTree += (_, _) => _activeAlbumMenu?.Close();
        }

        AlbumsViewModel? AlbumsModel => (DataContext as MusifyViewModel)?.Albums;

        void OnAlbumCardClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var card = sender as Button;
            var album = (card?.DataContext as CollectionViewModel)?.Album;
            if (card == null || album == null || AlbumsModel == null)
                return;

            _activeAlbumMenu?.Close();

            var contextMenu = new ContextMenu
            {
                Classes = { "musify-album-context" },
                Placement = PlacementMode.Pointer,
                Items =
                {
                    new MenuItem
                    {
                        Header = CreateMenuHeader("Reproducir a continuación", "Musify.Brush.Text.Secondary"),
                        IsEnabled = false,
                        Icon = CreateMenuIcon("QueuePlayNext"),
                        Classes = { "musify-album-context-item", "unavailable" },
                    },
                    new MenuItem
                    {
                        Header = CreateMenuHeader("Añadir a la cola", "Musify.Brush.Text.Secondary"),
                        IsEnabled = false,
                        Icon = CreateMenuIcon("QueueAdd"),
                        Classes = { "musify-album-context-item", "unavailable" },
                    },
                    CreatePlaylistMenuItem(album)
                }
            };

            var playlistAction = contextMenu.Items.OfType<MenuItem>().Last();
            playlistAction.PropertyChanged += OnPlaylistMenuPropertyChanged;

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
            var menu = sender as ContextMenu;
            if (menu == null)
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
            var item = sender as MenuItem;
            if (item == null
                || !item.IsSubMenuOpen
                || eventArgs.Property != MenuItem.IsSubMenuOpenProperty)
                return;

            Dispatcher.UIThread.Post(() =>
            {
                if (!item.IsSubMenuOpen)
                    return;

                var popup = item.GetVisualDescendants().OfType<Popup>().FirstOrDefault(candidate => candidate.IsOpen);
                var surface = popup?.Child as Border;
                if (surface != null)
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

        MenuItem CreatePlaylistMenuItem(Native.Core.Models.Albums.Album album)
        {
            var playlists = AlbumsModel?.PlaylistTargets() ?? [];
            var parent = new MenuItem
            {
                Header = CreateMenuHeader("Añadir álbum a una playlist", "Musify.Brush.Text.Secondary"),
                IsEnabled = playlists.Count > 0,
                Classes = { "musify-album-context-item" }
            };

            foreach (var playlist in playlists)
            {
                var item = new MenuItem
                {
                    Header = CreateMenuHeader(playlist.Name, "Musify.Brush.Text.Primary"),
                    Classes = { "musify-album-playlist-item" }
                };
                Avalonia.Automation.AutomationProperties.SetName(item, playlist.Name);

                item.Click += (_, _) => EventTask.RunTraced(
                    "Add album to playlist",
                    () => AddAlbumToPlaylistAsync(album.Id, playlist.Id));

                parent.Items.Add(item);
            }

            return parent;
        }

        async Task AddAlbumToPlaylistAsync(Guid albumId, Guid playlistId)
        {
            if (AlbumsModel != null)
                await AlbumsModel.AddAlbumToPlaylistAsync(albumId, playlistId);
        }

        MusifyIcon CreateMenuIcon(string kind)
        {
            var icon = new MusifyIcon { Kind = kind, Size = 18 };
            icon.Bind(TemplatedControl.ForegroundProperty, this.GetResourceObservable("Musify.Brush.Icon.Secondary"));
            return icon;
        }

        TextBlock CreateMenuHeader(string text, string foregroundResource)
        {
            var header = new TextBlock
            {
                Text = text,
                TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };
            header.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(foregroundResource));
            Avalonia.Automation.AutomationProperties.SetName(header, text);

            return header;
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
            if ((sender as Button) == null)
                return;

            eventArgs.Handled = true;
            OnAlbumCardClicked(sender, new RoutedEventArgs());
        }
    }
}
