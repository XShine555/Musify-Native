using System.Collections;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native.Shared.Components;
using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class AlbumsPage : UserControl
{
    private LibraryViewModel? _viewModel;
    private ContextMenu? _activeAlbumMenu;
    private Button? _activeAlbumCard;
    private TopLevel? _albumMenuOwner;
    private TopLevel? _albumMenuPopup;

    public AlbumsPage()
    {
        InitializeComponent();
        SizeChanged += (_, eventArgs) => UpdateResponsiveLayout(eventArgs.NewSize.Width);
        DataContextChanged += (_, _) => BindViewModel();
        AttachedToVisualTree += (_, _) =>
        {
            BindViewModel();
            UpdateResponsiveLayout(Bounds.Width);
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _activeAlbumMenu?.Close();
            UnbindViewModel();
        };
    }

    private void BindViewModel()
    {
        UnbindViewModel();
        _viewModel = DataContext as LibraryViewModel;
        if (_viewModel is not null)
            _viewModel.Albums.CollectionChanged += OnAlbumsChanged;
        UpdateResponsiveLayout(Bounds.Width);
    }

    private void UnbindViewModel()
    {
        if (_viewModel is not null) _viewModel.Albums.CollectionChanged -= OnAlbumsChanged;
        _viewModel = null;
    }

    private void OnAlbumsChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs) => UpdateResponsiveLayout(Bounds.Width);

    private void OnAlbumCardClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is not Button card || card.DataContext is not CollectionViewModel { Album: { } album } || _viewModel is null)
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
            if (!contextMenu.IsOpen) return;
            contextMenu.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsEnabled)?.Focus();
        }, DispatcherPriority.Input);
    }

    private void OnAlbumMenuKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        var menu = _activeAlbumMenu;
        if (menu is not { IsOpen: true } || eventArgs.Handled || eventArgs.Key != Key.Escape) return;

        var openSubmenu = GetMenuItems(menu.Items).FirstOrDefault(item => item.IsSubMenuOpen);
        if (openSubmenu is not null)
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

    private void OnAlbumMenuClosed(object? sender, EventArgs eventArgs)
    {
        if (sender is not ContextMenu menu) return;
        foreach (var item in GetMenuItems(menu.Items))
            item.PropertyChanged -= OnPlaylistMenuPropertyChanged;
        menu.RemoveHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown);
        menu.Closed -= OnAlbumMenuClosed;
        _albumMenuOwner?.RemoveHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown);
        _albumMenuPopup?.RemoveHandler(InputElement.KeyDownEvent, OnAlbumMenuKeyDown);
        if (!ReferenceEquals(_activeAlbumMenu, menu)) return;
        _activeAlbumMenu = null;
        _activeAlbumCard = null;
        _albumMenuOwner = null;
        _albumMenuPopup = null;
    }

    private void OnPlaylistMenuPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs eventArgs)
    {
        if (sender is not MenuItem { IsSubMenuOpen: true } item ||
            eventArgs.Property != MenuItem.IsSubMenuOpenProperty) return;

        Dispatcher.UIThread.Post(() =>
        {
            if (!item.IsSubMenuOpen) return;
            var popup = item.GetVisualDescendants().OfType<Popup>().FirstOrDefault(candidate => candidate.IsOpen);
            if (popup?.Child is Border surface)
                surface.Classes.Add("musify-album-playlist-submenu-surface");
        }, DispatcherPriority.Input);
    }

    private static IEnumerable<MenuItem> GetMenuItems(IEnumerable items)
    {
        foreach (var item in items.OfType<MenuItem>())
        {
            yield return item;
            foreach (var nested in GetMenuItems(item.Items)) yield return nested;
        }
    }

    private MenuItem CreatePlaylistMenuItem(Native.Core.Models.Album album)
    {
        var playlists = _viewModel?.Playlists.Where(item => item.Playlist is not null).ToArray() ?? [];
        var parent = new MenuItem
        {
            Header = CreateMenuHeader("Añadir álbum a una playlist", "Musify.Brush.Text.Secondary"),
            IsEnabled = playlists.Length > 0,
            Classes = { "musify-album-context-item" }
        };

        foreach (var collection in playlists)
        {
            var playlist = collection.Playlist!;
            var item = new MenuItem
            {
                Header = CreateMenuHeader(playlist.Name, "Musify.Brush.Text.Primary"),
                Classes = { "musify-album-playlist-item" }
            };
            Avalonia.Automation.AutomationProperties.SetName(item, playlist.Name);
            item.Click += async (_, _) =>
            {
                if (_viewModel is not null)
                    await _viewModel.AddAlbumToPlaylistAsync(album.Id, playlist.Id);
            };
            parent.Items.Add(item);
        }

        return parent;
    }

    private MusifyIcon CreateMenuIcon(string kind)
    {
        var icon = new MusifyIcon { Kind = kind, Size = 18 };
        icon.Bind(TemplatedControl.ForegroundProperty, this.GetResourceObservable("Musify.Brush.Icon.Secondary"));
        return icon;
    }

    private TextBlock CreateMenuHeader(string text, string foregroundResource)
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

    private void OnAlbumCardKeyDown(object? sender, KeyEventArgs eventArgs)
    {
        if (eventArgs.Key != Key.Apps &&
            (eventArgs.Key != Key.F10 || !eventArgs.KeyModifiers.HasFlag(KeyModifiers.Shift))) return;
        eventArgs.Handled = true;
        OnAlbumCardClicked(sender, new RoutedEventArgs());
    }

    private void OnAlbumCardContextRequested(object? sender, ContextRequestedEventArgs eventArgs)
    {
        if (sender is not Button) return;
        eventArgs.Handled = true;
        OnAlbumCardClicked(sender, new RoutedEventArgs());
    }

    private void UpdateResponsiveLayout(double width)
    {
        var applicationWidth = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? width;
        var isCompact = applicationWidth <= 1024;
        var hasAlbums = _viewModel?.Albums.Count > 0;
        PageContent.Margin = isCompact ? new Avalonia.Thickness(24, 16, 24, 24) : new Avalonia.Thickness(24);
        AlbumsHeader.Subtitle = isCompact
            ? "Create albums and organize your music."
            : "Create albums and organize your songs in one place.";
        MobileCreate.IsVisible = isCompact && hasAlbums;
        EmptyArea.IsVisible = isCompact && !hasAlbums;
        AlbumScroll.IsVisible = !isCompact || hasAlbums;
        AlbumScroll.HorizontalScrollBarVisibility = isCompact
            ? Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
            : Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        AlbumScroll.VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        AlbumGallery.IsVisible = !isCompact;
        DesktopGallery.IsVisible = !isCompact;
        MobileAlbumGallery.IsVisible = isCompact && hasAlbums;
    }
}
