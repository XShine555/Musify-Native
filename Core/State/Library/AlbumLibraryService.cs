using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.State.Library
{
    public sealed class AlbumLibraryService(IMusifyApi api, SessionState session, LibraryStore library)
        : LibraryWriteService(api, session, library)
    {
        int _creationBlocked;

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
                throw new UserMessageException(UiText.AlbumAlreadyCreated);

            var trackIds = ValidateSelectedTracks(lease, selectedTrackIds);
            var reservation = await UploadPictureAsync(
                lease,
                picture,
                content,
                Api.Uploads.ReserveAlbumPictureAsync);
            lease.ThrowIfStale();

            if (Interlocked.CompareExchange(ref _creationBlocked, 1, 0) != 0)
                throw new UserMessageException(UiText.AlbumAlreadyCreated);

            Album album;
            try
            {
                lease.ThrowIfStale();
                album = await Api.Albums.CreateAlbumAsync(
                    new AlbumWriteRequest(title.Trim(), description, releaseYear, reservation.IntentId),
                    lease.Token);
                lease.ThrowIfStale();
            }
            catch (MusifyApiException exception)
                when (exception.StatusCode != null
                    && (int)exception.StatusCode >= 400 && (int)exception.StatusCode < 500)
            {
                lease.ThrowIfStale();
                Volatile.Write(ref _creationBlocked, 0);
                throw;
            }
            catch (Exception exception)
            {
                lease.ThrowIfStale();
                var unknown = new UserMessageException(UiText.AlbumCreationUnconfirmed, exception);

                return new AlbumCreateResult(null, true, unknown, null);
            }

            Exception? addTrackError = null;
            foreach (var trackId in trackIds)
            {
                try
                {
                    lease.ThrowIfStale();
                    await Api.Albums.AddTrackToAlbumAsync(album.Id, trackId, lease.Token);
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

            var refreshError = await RefreshAfterAlbumWriteAsync(lease);

            return new AlbumCreateResult(album, false, addTrackError, refreshError);
        }

        IReadOnlyList<Guid> ValidateSelectedTracks(SessionLease lease, IReadOnlyCollection<Guid>? selectedTrackIds)
        {
            if (!Library.IsCurrentFor(lease))
                throw new UserMessageException(UiText.LibraryChangedBeforeAlbumCreated);

            var ownedTracks = Library.Snapshot.OwnedTracks
                .Where(track => track.OwnerUserId == lease.UserId)
                .Select(track => track.Id)
                .ToHashSet();
            var trackIds = (selectedTrackIds ?? []).Distinct().ToArray();
            if (trackIds.Any(trackId => !ownedTracks.Contains(trackId)))
                throw new UserMessageException(UiText.OnlyOwnTracksCanBeAddedToAlbum);

            return trackIds;
        }

        async Task<Exception?> RefreshAfterAlbumWriteAsync(SessionLease lease)
        {
            try
            {
                return await Library.RefreshAsync(lease);
            }
            catch (Exception exception)
            {
                lease.ThrowIfStale();
                return exception;
            }
        }
    }
}
