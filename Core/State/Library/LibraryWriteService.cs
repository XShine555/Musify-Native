using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.State.Library
{
    public abstract class LibraryWriteService
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        protected LibraryWriteService(IMusifyApi api, SessionState session, LibraryStore library)
        {
            _api = api;
            _session = session;
            Library = library;
        }

        protected LibraryStore Library { get; }

        protected IMusifyApi Api => _api;

        protected void EnsureWriteLease(SessionLease lease)
        {
            if (!ReferenceEquals(lease.Owner, _session))
                throw new InvalidOperationException("The session lease belongs to a different SessionState.");
            if (string.IsNullOrWhiteSpace(lease.UserId))
                throw new SignInRequiredException();
            lease.ThrowIfStale();
        }

        protected async Task<UploadReservation> UploadPictureAsync(
            SessionLease lease,
            PictureUploadRequest picture,
            Stream content,
            Func<PictureUploadRequest, CancellationToken, Task<UploadReservation>> reserve)
        {
            EnsureWriteLease(lease);

            var reservation = await reserve(picture, lease.Token);
            lease.ThrowIfStale();

            await Api.Uploads.UploadPictureAsync(reservation, content, lease.Token);
            lease.ThrowIfStale();

            return reservation;
        }

        protected static async Task<Exception?> TryRefreshAsync(SessionLease lease, Func<Task> refresh)
        {
            try
            {
                await refresh();

                return null;
            }
            catch (Exception exception)
            {
                lease.ThrowIfStale();

                return exception;
            }
        }

        protected async Task RefreshAsync(SessionLease lease)
        {
            EnsureWriteLease(lease);

            var error = await Library.RefreshAsync(lease);
            lease.ThrowIfStale();
            if (error != null)
                throw error;
        }

        protected async Task<Exception?> RefreshPlaylistsAsync(SessionLease lease)
        {
            EnsureWriteLease(lease);

            var result = await Library.RefreshPlaylistsAsync(lease);
            lease.ThrowIfStale();
            if (!result.PlaylistEndpointSucceeded)
                throw result.Error ?? new InvalidOperationException("The playlist refresh did not complete.");

            return result.Error;
        }
    }
}
