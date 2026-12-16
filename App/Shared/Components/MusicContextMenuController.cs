using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.State.Session;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;

namespace Musify.Native.Shared.Components
{
    public sealed class MusicContextMenuController : IDisposable
    {
        static readonly CompositeFormat _deletePlaylistConfirmation =
            CompositeFormat.Parse(UiText.DeletePlaylistConfirmationFormat);

        readonly Control _host;

        readonly MusifyViewModel _viewModel;

        readonly IDialogService _dialogService;

        ContextMenu? _activeMenu;

        bool _disposed;

        public MusicContextMenuController(Control host, MusifyViewModel viewModel, IDialogService dialogService)
        {
            _host = host;
            _viewModel = viewModel;
            _dialogService = dialogService;
            host.AddHandler(Control.ContextRequestedEvent, OnContextRequested);
            host.AddHandler(TrackMenuButton.MenuRequestedEvent, OnMenuRequested);
        }

        void OnContextRequested(object? sender, ContextRequestedEventArgs eventArgs)
        {
            if (_disposed || eventArgs.Handled || eventArgs.Source is not Visual source)
                return;

            if (ShowMenu(source, PlacementMode.Pointer))
                eventArgs.Handled = true;
        }

        void OnMenuRequested(object? sender, RoutedEventArgs eventArgs)
        {
            if (_disposed || eventArgs.Handled || eventArgs.Source is not Visual source)
                return;

            if (ShowMenu(source, PlacementMode.BottomEdgeAlignedRight))
                eventArgs.Handled = true;
        }

        bool ShowMenu(Visual source, PlacementMode placement)
        {
            if (!TryResolveTarget(source, out var anchor, out var track, out var collection))
                return false;

            List<MenuItem> items;
            if (track != null)
                items = BuildTrackItems(track);
            else if (collection != null)
                items = BuildCollectionItems(collection);
            else
                return false;

            if (items.Count == 0)
                return false;

            _activeMenu?.Close();

            var menu = new ContextMenu { Classes = { "musify-album-context" }, Placement = placement };
            foreach (var item in items)
                menu.Items.Add(item);

            MenuExitMotion.Attach(menu);

            var menuButton = source as TrackMenuButton;
            menuButton?.Classes.Add("menu-open");

            menu.Closed += (_, _) =>
            {
                menuButton?.Classes.Remove("menu-open");
                if (ReferenceEquals(_activeMenu, menu))
                    _activeMenu = null;
                if (ReferenceEquals(anchor.ContextMenu, menu))
                    anchor.ContextMenu = null;
            };

            _activeMenu = menu;
            anchor.ContextMenu = menu;
            menu.Open(anchor);
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _host.RemoveHandler(Control.ContextRequestedEvent, OnContextRequested);
            _host.RemoveHandler(TrackMenuButton.MenuRequestedEvent, OnMenuRequested);
            _activeMenu?.Close();
            _activeMenu = null;
        }

        static bool TryResolveTarget(
            Visual source,
            [NotNullWhen(true)] out Control? anchor,
            out TrackViewModel? track,
            out CollectionViewModel? collection)
        {
            for (Visual? visual = source; visual != null; visual = visual.GetVisualParent())
            {
                if (visual is not Control control)
                    continue;

                if (control.DataContext is TrackViewModel foundTrack)
                {
                    (anchor, track, collection) = (control, foundTrack, null);
                    return true;
                }

                if (control.DataContext is CollectionViewModel foundCollection && foundCollection.IsAlbum == false)
                {
                    (anchor, track, collection) = (control, null, foundCollection);
                    return true;
                }
            }

            (anchor, track, collection) = (null, null, null);
            return false;
        }

        List<MenuItem> BuildTrackItems(TrackViewModel track)
        {
            var queue = _viewModel.Queue;
            var items = new List<MenuItem>
            {
                Action(UiText.PlayNow, "PlayOutlined", track.CanPlay, () => track.PlayCommand.Execute(null)),
                Action(
                    UiText.PlayNext,
                    "QueuePlayNext",
                    queue.PlayNextCommand.CanExecute(track),
                    () => queue.PlayNextCommand.Execute(track)),
                Action(
                    UiText.AddToQueue,
                    "QueueAdd",
                    queue.AddToQueueCommand.CanExecute(track),
                    () => queue.AddToQueueCommand.Execute(track))
            };

            if (_viewModel.IsSignedIn)
            {
                items.Add(Action(track.IsLiked ? UiText.RemoveFromFavorites : UiText.AddToFavorites, "Heart", enabled: true,
                    () => track.ToggleLikeCommand.Execute(null)));
                items.Add(BuildPlaylistPicker(track));
            }

            if (track.QueueEntryId != null && _viewModel.Queue.RemoveQueueEntryCommand.CanExecute(track))
                items.Add(Action(
                    UiText.RemoveFromQueue,
                    "TrashOutlined",
                    enabled: true,
                    () => _viewModel.Queue.RemoveQueueEntryCommand.Execute(track)));

            var selected = _viewModel.Library.SelectedCollection;
            var playlist = selected?.Playlist;
            if (_viewModel.Library.CanManageSelectedCollection
                && selected != null
                && playlist != null
                && selected.Tracks.Any(item => item.Id == track.Id))
            {
                items.Add(Action(
                    UiText.RemoveFromPlaylist,
                    "TrashOutlined",
                    enabled: true,
                    () => _viewModel.Background.Run(
                        token => _viewModel.Library.RemoveTrackFromPlaylistAsync(
                            playlist.Id,
                            track.Id,
                            token),
                        "Remove track from playlist")));
            }

            return items;
        }

        MenuItem BuildPlaylistPicker(TrackViewModel track)
        {
            var playlists = _viewModel.Library.Playlists.Where(item => item.Playlist != null).ToArray();
            var parent = new MenuItem
            {
                Header = Header(UiText.AddToPlaylist, "Musify.Brush.Text.Secondary"),
                Icon = Icon("Playlist"),
                IsEnabled = playlists.Length > 0,
                Classes = { "musify-album-context-item" }
            };

            foreach (var collection in playlists)
            {
                var playlist = collection.Playlist;
                if (playlist == null)
                    continue;

                var item = new MenuItem
                {
                    Header = Header(playlist.Name, "Musify.Brush.Text.Primary"),
                    Classes = { "musify-album-playlist-item" }
                };
                Avalonia.Automation.AutomationProperties.SetName(item, playlist.Name);
                item.Click += (_, _) => _viewModel.Background.Run(
                    token => _viewModel.Library.AddTrackToPlaylistAsync(
                        playlist.Id,
                        track.Id,
                        token),
                    "Add track to playlist");
                parent.Items.Add(item);
            }

            return parent;
        }

        List<MenuItem> BuildCollectionItems(CollectionViewModel collection)
        {
            var hasTracks = collection.TrackCount == null || collection.TrackCount > 0;
            var queue = _viewModel.Queue;

            // The web album card keeps both queue actions inactive, so only playlists and mixes queue here.
            var canQueue = hasTracks && (collection.Playlist != null || collection.Mix != null);
            var items = new List<MenuItem>
            {
                Action(
                    collection.IsMix ? UiText.PlayMix : UiText.PlayPlaylist,
                    "PlayOutlined",
                    hasTracks,
                    () => collection.PlayCommand.Execute(null)),
                Action(
                    UiText.PlayNext,
                    "QueuePlayNext",
                    canQueue && queue.PlayCollectionNextCommand.CanExecute(collection),
                    () => queue.PlayCollectionNextCommand.Execute(collection)),
                Action(
                    UiText.AddToQueue,
                    "QueueAdd",
                    canQueue && queue.AddCollectionToQueueCommand.CanExecute(collection),
                    () => queue.AddCollectionToQueueCommand.Execute(collection))
            };

            var playlist = collection.Playlist;

            // The web menu lists sharing without any behavior behind it, so it stays inactive here.
            if (playlist != null)
                items.Add(Action(UiText.SharePlaylist, "ShareAltOutlined", enabled: false, () =>
                {
                }));

            if (playlist != null
                && _viewModel.IsSignedIn
                && _viewModel.Library.Playlists.Any(item => item.Playlist?.Id == playlist.Id))
            {
                items.Add(Action(
                    UiText.DeletePlaylist,
                    "TrashOutlined",
                    enabled: true,
                    () => _viewModel.Background.Run(
                        token => ConfirmPlaylistDeletionAsync(playlist, token),
                        "Delete playlist")));
            }

            return items;
        }

        async Task ConfirmPlaylistDeletionAsync(Playlist playlist, CancellationToken cancellationToken)
        {
            SessionLease? lease = null;
            try
            {
                lease = _viewModel.Library.CaptureWriteLease(token: cancellationToken);

                if (!await _dialogService.ConfirmAsync(
                    string.Format(CultureInfo.CurrentCulture, _deletePlaylistConfirmation, playlist.Name),
                    lease.Token))
                    return;

                lease.ThrowIfStale();
                await _viewModel.Library.DeletePlaylistAsync(playlist.Id, lease);
            }
            catch (OperationCanceledException) when (lease?.Token.IsCancellationRequested == true)
            {
            }
            finally
            {
                lease?.Dispose();
            }
        }

        MenuItem Action(string header, string icon, bool enabled, Action invoke)
        {
            var item = new MenuItem
            {
                Header = Header(header, "Musify.Brush.Text.Secondary"),
                Icon = Icon(icon),
                IsEnabled = enabled,
                Classes = { "musify-album-context-item" }
            };
            if (!enabled)
                item.Classes.Add("unavailable");
            item.Click += (_, _) => invoke();
            return item;
        }

        MusifyIcon Icon(string kind)
        {
            var icon = new MusifyIcon { Kind = kind, Size = 18 };
            icon.Bind(TemplatedControl.ForegroundProperty, _host.GetResourceObservable("Musify.Brush.Icon.Secondary"));
            return icon;
        }

        TextBlock Header(string text, string foregroundResource)
        {
            var header = new TextBlock
            {
                Text = text,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };
            header.Bind(TextBlock.ForegroundProperty, _host.GetResourceObservable(foregroundResource));
            Avalonia.Automation.AutomationProperties.SetName(header, text);
            return header;
        }
    }
}
