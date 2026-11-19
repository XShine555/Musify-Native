using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Native.Core.Models.Playlists;
using Native.Core.Services.Ui;
using Native.Core.State.Session;
using Native.Core.ViewModels;

namespace Native.Shared.Components
{
    /// <summary>
    /// Right-click (and Menu key / Shift+F10) actions for songs, playlists and mixes, mirroring the web's
    /// MusicContextMenu. One handler on the shell serves every page that renders those items.
    /// Actions the client cannot perform yet (queue insertion, sharing) are not offered or are shown disabled.
    /// </summary>
    public sealed class MusicContextMenuController : IDisposable
    {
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
        }

        void OnContextRequested(object? sender, ContextRequestedEventArgs eventArgs)
        {
            if (_disposed)
                return;

            var source = eventArgs.Source as Visual;
            if (eventArgs.Handled || source == null)
                return;

            if (!TryResolveTarget(source, out var anchor, out var track, out var collection))
                return;

            var items = track != null ? BuildTrackItems(track) : BuildCollectionItems(collection!);
            if (items.Count == 0)
                return;

            eventArgs.Handled = true;
            _activeMenu?.Close();

            var menu = new ContextMenu { Classes = { "musify-album-context" }, Placement = PlacementMode.Pointer };
            foreach (var item in items)
                menu.Items.Add(item);

            menu.Closed += (_, _) =>
            {
                if (ReferenceEquals(_activeMenu, menu))
                    _activeMenu = null;
                // The menu is rebuilt per request; leaving it attached would shadow this handler next time.
                if (ReferenceEquals(anchor.ContextMenu, menu))
                    anchor.ContextMenu = null;
            };

            _activeMenu = menu;
            anchor.ContextMenu = menu;
            menu.Open(anchor);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _host.RemoveHandler(Control.ContextRequestedEvent, OnContextRequested);
            _activeMenu?.Close();
            _activeMenu = null;
        }

        static bool TryResolveTarget(
            Visual source,
            out Control anchor,
            out TrackViewModel? track,
            out CollectionViewModel? collection)
        {
            for (Visual? visual = source; visual != null; visual = visual.GetVisualParent())
            {
                var control = visual as Control;
                if (control == null)
                    continue;

                var foundTrack = control.DataContext as TrackViewModel;
                if (foundTrack != null)
                {
                    (anchor, track, collection) = (control, foundTrack, null);
                    return true;
                }

                // Albums keep their own menu on the albums gallery; mixes and playlists use this one.
                var foundCollection = control.DataContext as CollectionViewModel;
                if (foundCollection != null && foundCollection.IsAlbum == false)
                {
                    (anchor, track, collection) = (control, null, foundCollection);
                    return true;
                }
            }

            (anchor, track, collection) = (null!, null, null);
            return false;
        }

        List<MenuItem> BuildTrackItems(TrackViewModel track)
        {
            var items = new List<MenuItem>
            {
                Action("Play now", "PlayOutlined", track.CanPlay, () => _ = track.PlayCommand.ExecuteAsync()),
                Unavailable("Play next", "QueuePlayNext"),
                Unavailable("Add to queue", "QueueAdd")
            };

            if (_viewModel.IsSignedIn)
            {
                items.Add(Action(track.IsLiked ? "Remove from favorites" : "Add to favorites", "Heart", enabled: true,
                    () => _ = track.ToggleLikeCommand.ExecuteAsync()));
                items.Add(BuildPlaylistPicker(track));
            }

            if (track.QueueEntryId != null && _viewModel.Queue.RemoveQueueEntryCommand.CanExecute(track))
                items.Add(Action(
                    "Remove from queue",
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
                    "Remove from playlist",
                    "TrashOutlined",
                    enabled: true,
                    () => _ = _viewModel.Library.RemoveTrackFromPlaylistAsync(
                        playlist.Id,
                        track.Id,
                        token: CancellationToken.None)));
            }

            return items;
        }

        MenuItem BuildPlaylistPicker(TrackViewModel track)
        {
            var playlists = _viewModel.Library.Playlists.Where(item => item.Playlist != null).ToArray();
            var parent = new MenuItem
            {
                Header = Header("Add to playlist", "Musify.Brush.Text.Secondary"),
                Icon = Icon("Playlist"),
                IsEnabled = playlists.Length > 0,
                Classes = { "musify-album-context-item" }
            };

            foreach (var collection in playlists)
            {
                var playlist = collection.Playlist!;
                var item = new MenuItem
                {
                    Header = Header(playlist.Name, "Musify.Brush.Text.Primary"),
                    Classes = { "musify-album-playlist-item" }
                };
                Avalonia.Automation.AutomationProperties.SetName(item, playlist.Name);
                item.Click += (_, _) => _ = _viewModel.Library.AddTrackToPlaylistAsync(
                    playlist.Id,
                    track.Id,
                    token: CancellationToken.None);
                parent.Items.Add(item);
            }

            return parent;
        }

        List<MenuItem> BuildCollectionItems(CollectionViewModel collection)
        {
            var hasTracks = collection.TrackCount == null || collection.TrackCount > 0;
            var noun = collection.IsMix ? "mix" : "playlist";
            var items = new List<MenuItem>
            {
                Action($"Play {noun}", "PlayOutlined", hasTracks, () => _ = collection.PlayCommand.ExecuteAsync()),
                Unavailable("Play next", "QueuePlayNext"),
                Unavailable("Add to queue", "QueueAdd")
            };

            var playlist = collection.Playlist;
            if (playlist != null
                && _viewModel.IsSignedIn
                && _viewModel.Library.Playlists.Any(item => item.Playlist?.Id == playlist.Id))
            {
                items.Add(Action(
                    "Delete playlist",
                    "TrashOutlined",
                    enabled: true,
                    () => _ = ConfirmPlaylistDeletionAsync(playlist)));
            }

            return items;
        }

        async Task ConfirmPlaylistDeletionAsync(Playlist playlist)
        {
            SessionLease? lease = null;
            try
            {
                lease = _viewModel.Library.CaptureWriteLease(token: CancellationToken.None);

                if (!await _dialogService.ConfirmAsync($"Delete playlist ‘{playlist.Name}’ permanently?", lease.Token))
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

        MenuItem Unavailable(string header, string icon) =>
            Action(header, icon, enabled: false, () =>
            {
            });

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
