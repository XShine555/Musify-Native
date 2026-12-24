using System.Windows.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed class MusicMenuViewModel(
        QueueViewModel queue,
        LibraryCatalog catalog,
        CollectionBrowser browser,
        PlaylistAccess access,
        LibraryEdits edits,
        SessionState session,
        BackgroundWork background)
    {
        public IReadOnlyList<MenuAction> BuildTrackActions(TrackViewModel track)
        {
            var actions = new List<MenuAction>
            {
                MenuAction.Create(
                    UiText.PlayNow,
                    IconKind.PlayOutlined,
                    track.CanPlay,
                    () => track.PlayCommand.Execute(null)),
                FromCommand(UiText.PlayNext, IconKind.QueuePlayNext, queue.PlayNextCommand, track),
                FromCommand(UiText.AddToQueue, IconKind.QueueAdd, queue.AddToQueueCommand, track)
            };

            if (session.IsSignedIn)
            {
                actions.Add(MenuAction.Create(
                    track.IsLiked ? UiText.RemoveFromFavorites : UiText.AddToFavorites,
                    IconKind.Heart,
                    isEnabled: true,
                    () => track.ToggleLikeCommand.Execute(null)));
                actions.Add(BuildPlaylistPicker(track));
            }

            if (track.QueueEntryId != null && queue.RemoveQueueEntryCommand.CanExecute(track))
                actions.Add(FromCommand(
                    UiText.RemoveFromQueue,
                    IconKind.TrashOutlined,
                    queue.RemoveQueueEntryCommand,
                    track));

            var openPlaylist = FindOpenPlaylistWith(track);
            if (openPlaylist != null)
                actions.Add(MenuAction.Create(
                    UiText.RemoveFromPlaylist,
                    IconKind.TrashOutlined,
                    isEnabled: true,
                    () => RemoveFromPlaylist(openPlaylist, track)));

            return actions;
        }

        public IReadOnlyList<MenuAction> BuildCollectionActions(CollectionViewModel collection, IDialogService dialogs)
        {
            var hasTracks = collection.TrackCount == null || collection.TrackCount > 0;
            var canQueue = hasTracks && (collection.Playlist != null || collection.Mix != null);
            var actions = new List<MenuAction>
            {
                MenuAction.Create(
                    collection.IsMix ? UiText.PlayMix : UiText.PlayPlaylist,
                    IconKind.PlayOutlined,
                    hasTracks,
                    () => collection.PlayCommand.Execute(null)),
                MenuAction.Create(
                    UiText.PlayNext,
                    IconKind.QueuePlayNext,
                    canQueue && queue.PlayCollectionNextCommand.CanExecute(collection),
                    () => queue.PlayCollectionNextCommand.Execute(collection)),
                MenuAction.Create(
                    UiText.AddToQueue,
                    IconKind.QueueAdd,
                    canQueue && queue.AddCollectionToQueueCommand.CanExecute(collection),
                    () => queue.AddCollectionToQueueCommand.Execute(collection))
            };

            var playlist = collection.Playlist;
            if (playlist == null)
                return actions;

            actions.Add(MenuAction.Unavailable(UiText.SharePlaylist, IconKind.ShareAltOutlined));
            if (access.CanLeave(playlist))
                actions.Add(MenuAction.Create(
                    UiText.LeavePlaylist,
                    IconKind.Logout,
                    isEnabled: true,
                    () => Leave(playlist)));

            if (access.CanDelete(playlist))
                actions.Add(MenuAction.Create(
                    UiText.DeletePlaylist,
                    IconKind.TrashOutlined,
                    isEnabled: true,
                    () => Delete(playlist, dialogs)));

            return actions;
        }

        static MenuAction FromCommand(string label, IconKind icon, ICommand command, TrackViewModel track) =>
            MenuAction.Create(label, icon, command.CanExecute(track), () => command.Execute(track));

        MenuAction BuildPlaylistPicker(TrackViewModel track) => MenuAction.Submenu(
            UiText.AddToPlaylist,
            IconKind.Playlist,
            catalog.Playlists
                .Select(item => item.Playlist)
                .OfType<Playlist>()
                .Select(playlist => MenuAction.Create(
                    playlist.Name,
                    IconKind.Unknown,
                    isEnabled: true,
                    () => AddToPlaylist(playlist, track)))
                .ToArray());

        Playlist? FindOpenPlaylistWith(TrackViewModel track)
        {
            var selected = browser.Selected;
            var isRemovable = access.CanManageSelected
                && selected != null
                && selected.Tracks.Any(item => item.Id == track.Id);

            return isRemovable ? selected?.Playlist : null;
        }

        void AddToPlaylist(Playlist playlist, TrackViewModel track) => background.Run(
            token => edits.AddTrackToPlaylistAsync(playlist.Id, track.Id, token),
            "Add track to playlist");

        void RemoveFromPlaylist(Playlist playlist, TrackViewModel track) => background.Run(
            token => edits.RemoveTrackFromPlaylistAsync(playlist.Id, track.Id, token),
            "Remove track from playlist");

        void Leave(Playlist playlist) => background.Run(
            token => edits.LeavePlaylistAsync(playlist.Id, token),
            "Leave playlist");

        void Delete(Playlist playlist, IDialogService dialogs) => background.Run(
            token => DeleteAsync(playlist, dialogs, token),
            "Delete playlist");

        async Task DeleteAsync(
            Playlist playlist,
            IDialogService dialogs,
            CancellationToken cancellationToken)
        {
            using var lease = edits.CaptureWriteLease(cancellationToken);
            try
            {
                var question = UiTextFormatter.Format(UiText.DeletePlaylistConfirmationFormat, playlist.Name);
                if (!await dialogs.ConfirmAsync(question, lease.Token))
                    return;

                lease.ThrowIfStale();
                await edits.DeletePlaylistAsync(playlist.Id, lease);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
            }
        }
    }
}
