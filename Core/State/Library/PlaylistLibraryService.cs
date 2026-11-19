using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.State.Library
{
    public sealed class PlaylistLibraryService(MusifyApiClient? api, SessionState session, LibraryStore library)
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
            string visibility,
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

        /// <summary>Uploads the picture, saves the full metadata, then attaches the picture with a separate PATCH.</summary>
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
                throw new InvalidOperationException("The library changed before the album could be added.");
            if (snapshot.Albums.All(album => album.Id != albumId))
                throw new InvalidOperationException("The album is no longer in your library.");
            if (snapshot.Playlists.All(playlist => playlist.Playlist.Id != playlistId))
                throw new InvalidOperationException("The playlist is no longer in your library.");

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
