using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.Tracks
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
            host.AddHandler(InputElement.HoldingEvent, OnHolding);
            host.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, true);
            host.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel, true);
        }

        static void OnPointerPressed(object? sender, PointerPressedEventArgs eventArgs) => HoldGesture.Clear();

        static void OnPointerReleased(object? sender, PointerReleasedEventArgs eventArgs)
        {
            if (HoldGesture.IsReleaseSuppressed)
                eventArgs.Handled = true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _host.RemoveHandler(Control.ContextRequestedEvent, OnContextRequested);
            _host.RemoveHandler(InputElement.HoldingEvent, OnHolding);
            _host.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
            _host.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
            _activeMenu?.Close();
            _activeMenu = null;
        }

        void OnContextRequested(object? sender, ContextRequestedEventArgs eventArgs)
        {
            if (_disposed || eventArgs.Handled || eventArgs.Source is not Visual source)
                return;

            if (ShowMenu(source))
                eventArgs.Handled = true;
        }

        void OnHolding(object? sender, HoldingRoutedEventArgs eventArgs)
        {
            if (_disposed || eventArgs.Handled || eventArgs.HoldingState != HoldingState.Started
                || eventArgs.PointerType != PointerType.Touch || eventArgs.Source is not Visual source)
                return;

            if (_activeMenu?.IsOpen == true)
                return;

            if (ShowMenu(source))
            {
                HoldGesture.SuppressRelease();
                eventArgs.Handled = true;
            }
        }

        bool ShowMenu(Visual source)
        {
            var target = ResolveTarget(source);
            if (target == null)
                return false;

            var items = BuildItems(target);
            if (items.Count == 0)
                return false;

            if (OptionSheet.IsPhoneWidth(source))
            {
                if (OptionSheet.IsAnyOpen)
                    return true;

                _activeMenu?.Close();
                OptionSheet.ShowMenuItems(source, target is TrackMenuTarget track ? track.Track.Title : ((CollectionMenuTarget)target).Collection.Title, items);
                return true;
            }

            _activeMenu?.Close();

            var menu = new ContextMenu { Classes = { "musify-album-context" }, Placement = PlacementMode.Pointer };
            foreach (var item in items)
                menu.Items.Add(item);

            MenuExitMotion.Attach(menu);

            menu.Closed += (_, _) =>
            {
                if (ReferenceEquals(_activeMenu, menu))
                    _activeMenu = null;
                if (ReferenceEquals(target.Anchor.ContextMenu, menu))
                    target.Anchor.ContextMenu = null;
            };

            _activeMenu = menu;
            target.Anchor.ContextMenu = menu;
            menu.Open(target.Anchor);
            return true;
        }

        static MenuTarget? ResolveTarget(Visual source)
        {
            for (Visual? visual = source; visual != null; visual = visual.GetVisualParent())
            {
                if (visual is not Control control)
                    continue;

                if (control.DataContext is TrackViewModel track)
                    return new TrackMenuTarget(control, track);

                if (control.DataContext is CollectionViewModel collection && collection.IsAlbum == false)
                    return new CollectionMenuTarget(control, collection);
            }

            return null;
        }

        List<MenuItem> BuildItems(MenuTarget target) => target switch
        {
            TrackMenuTarget trackTarget => BuildTrackItems(trackTarget.Track),
            CollectionMenuTarget collectionTarget => BuildCollectionItems(collectionTarget.Collection),
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown menu target.")
        };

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

            if (_viewModel.Account.IsSignedIn)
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
                AutomationProperties.SetName(item, playlist.Name);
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

            if (playlist != null)
                items.Add(Action(UiText.SharePlaylist, "ShareAltOutlined", enabled: false, () =>
                {
                }));

            if (playlist != null
                && _viewModel.Account.IsSignedIn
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
            using var lease = _viewModel.Library.CaptureWriteLease(cancellationToken: cancellationToken);
            try
            {
                if (!await _dialogService.ConfirmAsync(
                    string.Format(CultureInfo.CurrentCulture, _deletePlaylistConfirmation, playlist.Name),
                    lease.Token))
                    return;

                lease.ThrowIfStale();
                await _viewModel.Library.DeletePlaylistAsync(playlist.Id, lease);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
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
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Bind(TextBlock.ForegroundProperty, _host.GetResourceObservable(foregroundResource));
            AutomationProperties.SetName(header, text);
            return header;
        }

        abstract record MenuTarget(Control Anchor);

        sealed record TrackMenuTarget(Control Anchor, TrackViewModel Track) : MenuTarget(Anchor);

        sealed record CollectionMenuTarget(Control Anchor, CollectionViewModel Collection) : MenuTarget(Anchor);
    }
}
