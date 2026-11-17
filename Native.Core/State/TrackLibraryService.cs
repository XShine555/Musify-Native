using Native.Core.Models;
using Native.Core.Services;
using Native.Core.Api;

namespace Native.Core.State;

public sealed class TrackLibraryService(MusifyApiClient? api, SessionState session, LibraryStore library)
    : LibraryWriteService(api, session, library)
{
    public async Task<Track> UploadAsync(SessionLease lease, TrackUploadRequest request)
    {
        EnsureWriteLease(lease);
        var track = await Api.Uploads.UploadTrackAsync(request, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        var page = await Api.Tracks.GetUserTracksAsync(lease.UserId!, 1, LibraryPageLoader.PageSize, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        Library.UpdateOwnedTracksUnderLease(lease, page.Items);
        return track;
    }

    public async Task<Track> UpdateAsync(SessionLease lease, Guid trackId, TrackUpdateRequest request)
    {
        EnsureWriteLease(lease);
        var track = await Api.Tracks.UpdateTrackAsync(trackId, request, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        await RefreshAsync(lease).ConfigureAwait(false);
        return track;
    }

    public async Task<Track> UpdateWithCoverAsync(SessionLease lease, Guid trackId, string title,
        IReadOnlyList<string> tags, PictureUploadRequest picture, Stream content)
    {
        var reservation = await UploadPictureAsync(lease, picture, content, Api.Uploads.ReserveTrackPictureAsync).ConfigureAwait(false);
        lease.ThrowIfStale();
        var track = await Api.Tracks.UpdateTrackAsync(trackId,
            new TrackUpdateRequest(title.Trim(), tags, reservation.IntentId), lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        await RefreshAsync(lease).ConfigureAwait(false);
        return track;
    }

    public async Task DeleteAsync(SessionLease lease, Guid trackId)
    {
        EnsureWriteLease(lease);
        await Api.Tracks.DeleteTrackAsync(trackId, lease.Token).ConfigureAwait(false);
        lease.ThrowIfStale();
        await RefreshAsync(lease).ConfigureAwait(false);
    }
}
