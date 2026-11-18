using Native.Core.Api;
using Native.Core.Models.Uploads;
using Native.Core.State.Session;

namespace Native.Core.State.Library
{
    public abstract class LibraryWriteService
    {
        private readonly MusifyApiClient? _api;

        private readonly SessionState _session;

        protected LibraryWriteService(MusifyApiClient? api, SessionState session, LibraryStore library)
        {
            _api = api;
            _session = session ?? throw new ArgumentNullException(nameof(session));
            Library = library ?? throw new ArgumentNullException(nameof(library));
        }

        protected LibraryStore Library { get; }

        protected MusifyApiClient Api =>
            _api ?? throw new InvalidOperationException("Musify service configuration is missing.");

        protected void EnsureWriteLease(SessionLease lease)
        {
            ArgumentNullException.ThrowIfNull(lease);
            lease.ThrowIfStale();
            if (!ReferenceEquals(lease.Owner, _session))
                throw new InvalidOperationException("The session lease belongs to a different SessionState.");
            if (_api is null)
                throw new InvalidOperationException("Musify service configuration is missing.");
            if (string.IsNullOrWhiteSpace(lease.UserId))
                throw new InvalidOperationException("Sign in to use this feature.");
            lease.ThrowIfStale();
        }

        protected async Task<UploadReservation> UploadPictureAsync(
            SessionLease lease,
            PictureUploadRequest picture,
            Stream content,
            Func<PictureUploadRequest, CancellationToken, Task<UploadReservation>> reserve)
        {
            EnsureWriteLease(lease);

            var reservation = await reserve(picture, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            await Api.Uploads.UploadPictureAsync(reservation, content, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            return reservation;
        }

        protected async Task RefreshAsync(SessionLease lease)
        {
            EnsureWriteLease(lease);

            var error = await Library.RefreshAsync(lease).ConfigureAwait(false);
            lease.ThrowIfStale();
            if (error is not null)
                throw error;
        }

        protected async Task<Exception?> RefreshPlaylistsAsync(SessionLease lease)
        {
            EnsureWriteLease(lease);

            var result = await Library.RefreshPlaylistsAsync(lease).ConfigureAwait(false);
            lease.ThrowIfStale();
            if (!result.PlaylistEndpointSucceeded)
                throw result.Error ?? new InvalidOperationException("The playlist refresh did not complete.");

            return result.Error;
        }
    }
}
