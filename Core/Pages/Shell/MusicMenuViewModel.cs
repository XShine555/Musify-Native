using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Queue;
using Musify.Native.Core.Services.Background;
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
        public QueueViewModel Queue { get; } = queue;

        public bool IsSignedIn => session.IsSignedIn;

        public IReadOnlyList<Playlist> Playlists =>
            catalog.Playlists.Select(item => item.Playlist).OfType<Playlist>().ToArray();

        public Playlist? FindOpenPlaylistWith(TrackViewModel track)
        {
            var selected = browser.Selected;
            var isRemovable = access.CanManageSelected
                && selected != null
                && selected.Tracks.Any(item => item.Id == track.Id);

            return isRemovable ? selected?.Playlist : null;
        }

        public void AddToPlaylist(Playlist playlist, TrackViewModel track) => background.Run(
            token => edits.AddTrackToPlaylistAsync(playlist.Id, track.Id, token),
            "Add track to playlist");

        public void RemoveFromPlaylist(Playlist playlist, TrackViewModel track) => background.Run(
            token => edits.RemoveTrackFromPlaylistAsync(playlist.Id, track.Id, token),
            "Remove track from playlist");

        public bool CanLeave(Playlist playlist) => access.CanLeave(playlist);

        public void Leave(Playlist playlist) => background.Run(
            token => edits.LeavePlaylistAsync(playlist.Id, token),
            "Leave playlist");

        public bool CanDelete(Playlist playlist) => access.CanDelete(playlist);

        public void Delete(Playlist playlist, Func<CancellationToken, Task<bool>> confirm) => background.Run(
            token => DeleteAsync(playlist, confirm, token),
            "Delete playlist");

        async Task DeleteAsync(
            Playlist playlist,
            Func<CancellationToken, Task<bool>> confirm,
            CancellationToken cancellationToken)
        {
            using var lease = edits.CaptureWriteLease(cancellationToken);
            try
            {
                if (!await confirm(lease.Token))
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
