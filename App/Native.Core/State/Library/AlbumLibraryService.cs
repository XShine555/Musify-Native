using Native.Core.Api;
using Native.Core.Models.Albums;
using Native.Core.Models.Uploads;
using Native.Core.State.Session;

namespace Native.Core.State.Library
{
    public sealed class AlbumLibraryService(MusifyApiClient? api, SessionState session, LibraryStore library)
        : LibraryWriteService(api, session, library)
    {
        private int _creationBlocked;

        public bool IsCreationBlocked => Volatile.Read(ref _creationBlocked) != 0;

        public void ResetCreationBlock() => Volatile.Write(ref _creationBlocked, 0);

        public async Task<AlbumCreateResult> CreateWithCoverAsync(
            SessionLease lease,
            string title,
            string? description,
            int? releaseYear,
            PictureUploadRequest picture,
            Stream content,
            IReadOnlyCollection<Guid>? selectedTrackIds)
        {
            EnsureWriteLease(lease);
            if (IsCreationBlocked)
                throw new InvalidOperationException(
                    "This album was already created. Open a new album form before creating another one.");

            var trackIds = ValidateSelectedTracks(lease, selectedTrackIds);
            var reservation = await UploadPictureAsync(
                lease,
                picture,
                content,
                Api.Uploads.ReserveAlbumPictureAsync).ConfigureAwait(false);
            lease.ThrowIfStale();

            if (Interlocked.CompareExchange(ref _creationBlocked, 1, 0) != 0)
                throw new InvalidOperationException(
                    "This album was already created. Open a new album form before creating another one.");

            Album album;
            try
            {
                lease.ThrowIfStale();
                album = await Api.Albums.CreateAlbumAsync(
                    new AlbumWriteRequest(title.Trim(), description, releaseYear, reservation.IntentId),
                    lease.Token).ConfigureAwait(false);
                lease.ThrowIfStale();
            }
            catch (MusifyApiException exception)
                when (exception.StatusCode is { } statusCode
                    && (int)statusCode is >= 400 and < 500)
            {
                lease.ThrowIfStale();
                Volatile.Write(ref _creationBlocked, 0);
                throw;
            }
            catch (Exception exception)
            {
                lease.ThrowIfStale();
                var unknown = new InvalidOperationException(
                    $"Album creation could not be confirmed. Check your library before starting a new album form. {exception.Message}",
                    exception);

                return new AlbumCreateResult(null, true, unknown, null);
            }

            Exception? addTrackError = null;
            foreach (var trackId in trackIds)
            {
                try
                {
                    lease.ThrowIfStale();
                    await Api.Albums.AddTrackToAlbumAsync(album.Id, trackId, lease.Token).ConfigureAwait(false);
                    lease.ThrowIfStale();
                }
                catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    lease.ThrowIfStale();
                    addTrackError = exception;
                    break;
                }
            }

            var refreshError = await RefreshAfterAlbumWriteAsync(lease).ConfigureAwait(false);

            return new AlbumCreateResult(album, false, addTrackError, refreshError);
        }

        public async Task<Album> ChangeAsync(SessionLease lease, Guid albumId, ChangeAlbumRequest request)
        {
            EnsureWriteLease(lease);

            var album = await Api.Albums.ChangeAlbumAsync(albumId, request, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            await RefreshAsync(lease).ConfigureAwait(false);

            return album;
        }

        /// <summary>Uploads the picture, saves the full metadata, then attaches the picture with a separate PATCH.</summary>
        public async Task<Album> ChangeWithCoverAsync(
            SessionLease lease,
            Guid albumId,
            ChangeAlbumRequest request,
            PictureUploadRequest picture,
            Stream content)
        {
            var reservation = await UploadPictureAsync(
                lease,
                picture,
                content,
                Api.Uploads.ReserveAlbumPictureAsync).ConfigureAwait(false);
            lease.ThrowIfStale();

            await Api.Albums.ChangeAlbumAsync(albumId, request, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            var album = await Api.Albums.ChangeAlbumImageAsync(
                albumId,
                new ChangeAlbumImageRequest(reservation.IntentId),
                lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            await RefreshAsync(lease).ConfigureAwait(false);

            return album;
        }

        public async Task DeleteAsync(SessionLease lease, Guid albumId)
        {
            EnsureWriteLease(lease);

            await Api.Albums.DeleteAlbumAsync(albumId, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();

            await RefreshAsync(lease).ConfigureAwait(false);
        }

        public async Task AddTrackAsync(SessionLease lease, Guid albumId, Guid trackId)
        {
            EnsureWriteLease(lease);

            await Api.Albums.AddTrackToAlbumAsync(albumId, trackId, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();
        }

        public async Task RemoveTrackAsync(SessionLease lease, Guid albumId, Guid trackId)
        {
            EnsureWriteLease(lease);

            await Api.Albums.RemoveTrackFromAlbumAsync(albumId, trackId, lease.Token).ConfigureAwait(false);
            lease.ThrowIfStale();
        }

        private IReadOnlyList<Guid> ValidateSelectedTracks(SessionLease lease, IReadOnlyCollection<Guid>? selectedTrackIds)
        {
            var snapshot = Library.Snapshot;
            if (!Library.IsCurrentSnapshot(snapshot)
                || snapshot.AccountId != lease.UserId
                || snapshot.SessionGeneration != lease.Generation)
                throw new InvalidOperationException("The library changed before the album could be created.");

            var ownedTracks = snapshot.OwnedTracks
                .Where(track => track.OwnerUserId == lease.UserId)
                .Select(track => track.Id)
                .ToHashSet();
            var trackIds = (selectedTrackIds ?? []).Distinct().ToArray();
            if (trackIds.Any(trackId => !ownedTracks.Contains(trackId)))
                throw new InvalidOperationException("Only your own tracks can be added to this album.");

            return trackIds;
        }

        private async Task<Exception?> RefreshAfterAlbumWriteAsync(SessionLease lease)
        {
            try
            {
                return await Library.RefreshAsync(lease).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                lease.ThrowIfStale();
                return exception;
            }
        }
    }
}
