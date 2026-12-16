using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.State.Library
{
    public sealed class PlaylistLibraryService(IMusifyApi api, SessionState session, LibraryStore library)
        : LibraryWriteService(api, session, library)
    {
        public async Task<PlaylistWriteResult> CreateAsync(SessionLease lease, PlaylistWriteRequest request)
        {
            EnsureWriteLease(lease);

            var playlist = await Api.Playlists.CreatePlaylistAsync(request, lease.Token);
            lease.ThrowIfStale();

            var refreshError = await RefreshPlaylistsAsync(lease);

            return new PlaylistWriteResult(playlist, refreshError);
        }

        public async Task<PlaylistWriteResult> CreateWithCoverAsync(
            SessionLease lease,
            string name,
            string? description,
            PlaylistVisibility visibility,
            PictureUploadRequest picture,
            Stream content)
        {
            var reservation = await UploadPictureAsync(
                lease,
                picture,
                content,
                Api.Uploads.ReservePlaylistPictureAsync);
            lease.ThrowIfStale();

            var request = new PlaylistWriteRequest(name.Trim(), description, visibility, reservation.IntentId);
            var playlist = await Api.Playlists.CreatePlaylistAsync(request, lease.Token);
            lease.ThrowIfStale();

            var refreshError = await RefreshPlaylistsAsync(lease);

            return new PlaylistWriteResult(playlist, refreshError);
        }

        public async Task<PlaylistWriteResult> ChangeAsync(
            SessionLease lease,
            Guid playlistId,
            ChangePlaylistRequest request)
        {
            EnsureWriteLease(lease);

            var playlist = await Api.Playlists.ChangePlaylistAsync(playlistId, request, lease.Token);
            lease.ThrowIfStale();

            return await RefreshAfterChangeAsync(lease, playlist);
        }

        public async Task<PlaylistWriteResult> ChangeWithCoverAsync(
            SessionLease lease,
            Guid playlistId,
            ChangePlaylistRequest request,
            PictureUploadRequest picture,
            Stream content)
        {
            var reservation = await UploadPictureAsync(
                lease,
                picture,
                content,
                Api.Uploads.ReservePlaylistPictureAsync);
            lease.ThrowIfStale();

            await Api.Playlists.ChangePlaylistAsync(playlistId, request, lease.Token);
            lease.ThrowIfStale();

            var playlist = await Api.Playlists.ChangePlaylistImageAsync(
                playlistId,
                new ChangePlaylistImageRequest(reservation.IntentId),
                lease.Token);
            lease.ThrowIfStale();

            return await RefreshAfterChangeAsync(lease, playlist);
        }

        public async Task DeleteAsync(SessionLease lease, Guid playlistId)
        {
            EnsureWriteLease(lease);

            await Api.Playlists.DeletePlaylistAsync(playlistId, lease.Token);
            lease.ThrowIfStale();

            await RefreshAsync(lease);
        }

        public async Task AddTrackAsync(SessionLease lease, Guid playlistId, Guid trackId)
        {
            EnsureWriteLease(lease);

            await Api.Playlists.AddTrackToPlaylistAsync(playlistId, trackId, lease.Token);
            lease.ThrowIfStale();
        }

        public async Task RemoveTrackAsync(SessionLease lease, Guid playlistId, Guid trackId)
        {
            EnsureWriteLease(lease);

            await Api.Playlists.RemoveTrackFromPlaylistAsync(playlistId, trackId, lease.Token);
            lease.ThrowIfStale();
        }

        public async Task<int> AddAlbumAsync(SessionLease lease, Guid playlistId, Guid albumId)
        {
            EnsureWriteLease(lease);

            var snapshot = Library.Snapshot;
            if (!Library.IsCurrentSnapshot(snapshot)
                || snapshot.AccountId != lease.UserId
                || snapshot.SessionGeneration != lease.Generation)
                throw new UserMessageException(UiText.LibraryChangedBeforeAlbumAdded);
            if (snapshot.Albums.All(album => album.Id != albumId))
                throw new UserMessageException(UiText.AlbumNoLongerInLibrary);
            if (!snapshot.Playlists.Any(item => item.Playlist.Id == playlistId && item.Playlist.Role != ResourceRole.None))
                throw new UserMessageException(UiText.PlaylistNoLongerInLibrary);

            var addedCount = await Api.Playlists.AddAlbumToPlaylistAsync(
                playlistId,
                albumId,
                lease.Token);
            lease.ThrowIfStale();

            return addedCount;
        }

        async Task<PlaylistWriteResult> RefreshAfterChangeAsync(SessionLease lease, Playlist playlist)
        {
            var refreshError = await RefreshPlaylistsAsync(lease);

            return new PlaylistWriteResult(playlist, refreshError);
        }
    }
}
