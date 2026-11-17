using Native.Core.Models;
using Native.Core.Services;
using Native.Core.Api;

namespace Native.Core.State;

public sealed class PlaylistLibraryService(MusifyApiClient? api, SessionState session, LibraryStore library)
    : LibraryWriteService(api, session, library)
{
    public async Task<PlaylistWriteResult> CreateAsync(SessionLease lease, PlaylistWriteRequest request)
    {
        EnsureWriteLease(lease);
        var playlist = await Api.Playlists.CreatePlaylistAsync(request, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        var refreshError = await RefreshPlaylistsAsync(lease).ConfigureAwait(false);
        return new PlaylistWriteResult(playlist, refreshError);
    }

    public async Task<PlaylistWriteResult> CreateWithCoverAsync(SessionLease lease, string name, string? description,
        string visibility, PictureUploadRequest picture, Stream content)
    {
        var reservation = await UploadPictureAsync(lease, picture, content, Api.Uploads.ReservePlaylistPictureAsync).ConfigureAwait(false);
        lease.ThrowIfStale();
        var request = new PlaylistWriteRequest(name.Trim(), description, visibility, reservation.IntentId);
        var playlist = await Api.Playlists.CreatePlaylistAsync(request, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        var refreshError = await RefreshPlaylistsAsync(lease).ConfigureAwait(false);
        return new PlaylistWriteResult(playlist, refreshError);
    }

    public async Task<PlaylistWriteResult> UpdateAsync(SessionLease lease, Guid playlistId, PlaylistUpdateRequest request)
    {
        EnsureWriteLease(lease);
        return await UpdateCoreAsync(lease, playlistId, request).ConfigureAwait(false);
    }

    public async Task<PlaylistWriteResult> UpdateWithCoverAsync(SessionLease lease, Guid playlistId,
        PlaylistUpdateRequest request, PictureUploadRequest picture, Stream content)
    {
        var reservation = await UploadPictureAsync(lease, picture, content, Api.Uploads.ReservePlaylistPictureAsync).ConfigureAwait(false);
        return await UpdateCoreAsync(lease, playlistId, request with { NewPictureIntentId = reservation.IntentId }).ConfigureAwait(false);
    }

    public async Task DeleteAsync(SessionLease lease, Guid playlistId)
    {
        EnsureWriteLease(lease);
        await Api.Playlists.DeletePlaylistAsync(playlistId, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        await RefreshAsync(lease).ConfigureAwait(false);
    }

    public async Task AddTrackAsync(SessionLease lease, Guid playlistId, Guid trackId)
    {
        EnsureWriteLease(lease);
        await Api.Playlists.AddTrackToPlaylistAsync(playlistId, trackId, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
    }

    public async Task RemoveTrackAsync(SessionLease lease, Guid playlistId, Guid trackId)
    {
        EnsureWriteLease(lease);
        await Api.Playlists.RemoveTrackFromPlaylistAsync(playlistId, trackId, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
    }

    public async Task<int> AddAlbumAsync(SessionLease lease, Guid playlistId, Guid albumId)
    {
        EnsureWriteLease(lease);
        var snapshot = Library.Snapshot;
        if (!Library.IsCurrentSnapshot(snapshot) || snapshot.AccountId != lease.UserId ||
            snapshot.SessionGeneration != lease.Generation)
            throw new InvalidOperationException("The library changed before the album could be added.");
        if (snapshot.Albums.All(album => album.Id != albumId))
            throw new InvalidOperationException("The album is no longer in your library.");
        if (snapshot.Playlists.All(playlist => playlist.Playlist.Id != playlistId))
            throw new InvalidOperationException("The playlist is no longer in your library.");

        var addedCount = await Api.Playlists.AddAlbumToPlaylistAsync(playlistId, albumId, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        return addedCount;
    }

    private async Task<PlaylistWriteResult> UpdateCoreAsync(SessionLease lease, Guid playlistId, PlaylistUpdateRequest request)
    {
        EnsureWriteLease(lease);
        var playlist = await Api.Playlists.UpdatePlaylistAsync(playlistId, request, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        var refreshError = await RefreshPlaylistsAsync(lease).ConfigureAwait(false);
        return new PlaylistWriteResult(playlist, refreshError);
    }
}
