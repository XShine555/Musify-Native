using Native.Core.Api;
using Native.Core.Models.Tracks;
using Native.Core.Models.Uploads;
using Native.Core.State.Session;

namespace Native.Core.State.Library
{
    public sealed class TrackLibraryService(MusifyApiClient? api, SessionState session, LibraryStore library)
        : LibraryWriteService(api, session, library)
    {
        public async Task<Track> UploadAsync(SessionLease lease, TrackUploadRequest request)
        {
            EnsureWriteLease(lease);

            var track = await Api.Uploads.UploadTrackAsync(request, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            var page = await Api.Tracks.GetUserTracksAsync(
                lease.UserId!,
                1,
                LibraryPageLoader.PageSize,
                lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            Library.UpdateOwnedTracksUnderLease(lease, page.Items);

            return track;
        }

        public async Task<Track> ChangeAsync(SessionLease lease, Guid trackId, ChangeTrackRequest request)
        {
            EnsureWriteLease(lease);

            var track = await Api.Tracks.ChangeTrackAsync(trackId, request, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            await RefreshAsync(lease).ConfigureAwait(false);

            return track;
        }

        /// <summary>Uploads the picture, saves the full metadata, then attaches the picture with a separate PATCH.</summary>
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
                Api.Uploads.ReserveTrackPictureAsync).ConfigureAwait(false);
            lease.ThrowIfStale();

            await Api.Tracks.ChangeTrackAsync(trackId, request, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            var track = await Api.Tracks.ChangeTrackImageAsync(
                trackId,
                new ChangeTrackImageRequest(reservation.IntentId),
                lease.Token).ConfigureAwait(false);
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
}
