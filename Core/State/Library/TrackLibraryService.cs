using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.State.Library
{
    public sealed class TrackLibraryService(IMusifyApi api, SessionState session, LibraryStore library)
        : LibraryWriteService(api, session, library)
    {
        public async Task<Track> UploadAsync(SessionLease lease, TrackUploadRequest request)
        {
            EnsureWriteLease(lease);

            var track = await Api.Uploads.UploadTrackAsync(request, lease.Token);
            lease.ThrowIfStale();

            var userId = lease.UserId ?? throw new InvalidOperationException("Sign in to refresh your tracks.");
            var page = await Api.Tracks.GetUserTracksAsync(
                userId,
                1,
                LibraryPageLoader.PageSize,
                lease.Token);
            lease.ThrowIfStale();

            Library.UpdateOwnedTracksUnderLease(lease, page.Items);

            return track;
        }

        public async Task<Track> ChangeAsync(SessionLease lease, Guid trackId, ChangeTrackRequest request)
        {
            EnsureWriteLease(lease);

            var track = await Api.Tracks.ChangeTrackAsync(trackId, request, lease.Token);
            lease.ThrowIfStale();

            await RefreshAsync(lease);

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

            await RefreshAsync(lease);

            return track;
        }

        public async Task DeleteAsync(SessionLease lease, Guid trackId)
        {
            EnsureWriteLease(lease);

            await Api.Tracks.DeleteTrackAsync(trackId, lease.Token);
            lease.ThrowIfStale();

            await RefreshAsync(lease);
        }
    }
}
