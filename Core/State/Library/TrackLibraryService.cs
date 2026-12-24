using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.State.Library
{
    public sealed class TrackLibraryService(IMusifyApi api, SessionState session, LibraryStore library)
        : LibraryWriteService(api, session, library)
    {
        public async Task<TrackWriteResult> UploadAsync(SessionLease lease, TrackUploadRequest request)
        {
            EnsureWriteLease(lease);

            var track = await Api.Uploads.UploadTrackAsync(request, lease.Token);
            lease.ThrowIfStale();

            var refreshError = await TryRefreshAsync(lease, () => RefreshOwnedTracksAsync(lease));

            return new TrackWriteResult(track, refreshError);
        }

        public async Task<Track> ChangeAsync(SessionLease lease, Guid trackId, ChangeTrackRequest request)
        {
            EnsureWriteLease(lease);

            var track = await Api.Tracks.ChangeTrackAsync(trackId, request, lease.Token);
            lease.ThrowIfStale();

            Library.ReplaceTrackUnderLease(lease, track);

            return track;
        }

        public async Task<Track> ChangeWithCoverAsync(
            SessionLease lease,
            Guid trackId,
            ChangeTrackRequest request,
            PictureUploadRequest picture,
            Stream content)
        {
            var reservation = await UploadPictureAsync(
                lease,
                picture,
                content,
                Api.Uploads.ReserveTrackPictureAsync);
            lease.ThrowIfStale();

            await Api.Tracks.ChangeTrackAsync(trackId, request, lease.Token);
            lease.ThrowIfStale();

            var track = await Api.Tracks.ChangeTrackImageAsync(
                trackId,
                new ChangeTrackImageRequest(reservation.IntentId),
                lease.Token);
            lease.ThrowIfStale();

            Library.ReplaceTrackUnderLease(lease, track);

            return track;
        }

        public async Task<Exception?> DeleteAsync(SessionLease lease, Guid trackId)
        {
            EnsureWriteLease(lease);

            await Api.Tracks.DeleteTrackAsync(trackId, lease.Token);
            lease.ThrowIfStale();

            Library.RemoveTrackUnderLease(lease, trackId);

            return await TryRefreshAsync(lease, () => RefreshAsync(lease));
        }

        async Task RefreshOwnedTracksAsync(SessionLease lease)
        {
            var userId = lease.UserId ?? throw new SignInRequiredException();
            var page = await Api.Tracks.GetUserTracksAsync(
                userId,
                1,
                MusifyApiHttp.DefaultPageSize,
                lease.Token);
            lease.ThrowIfStale();

            Library.UpdateOwnedTracksUnderLease(lease, page.Items);
        }
    }
}
