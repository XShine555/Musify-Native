using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Api.Endpoints
{
    sealed class UploadsApi(MusifyApiHttp http) : IUploadsApi
    {
        public Task<UploadReservation> ReservePlaylistPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken) =>
            http.PostAsync<UploadReservation, PictureUploadRequest>(
                "playlists/upload-picture",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<UploadReservation> ReserveTrackPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken) =>
            http.PostAsync<UploadReservation, PictureUploadRequest>(
                "tracks/upload-picture",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<UploadReservation> ReserveAlbumPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken) =>
            http.PostAsync<UploadReservation, PictureUploadRequest>(
                "albums/upload-picture",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task UploadPictureAsync(
            UploadReservation reservation,
            Stream content,
            CancellationToken cancellationToken) =>
            http.PutStorageObjectAsync(reservation.UploadUrl, reservation.ContentType, content, cancellationToken);

        public async Task<Track> UploadTrackAsync(TrackUploadRequest request, CancellationToken cancellationToken)
        {
            var reservation = await http.PostAsync<TrackUploadUrls, TrackUploadUrlsRequest>(
                "tracks/upload-urls",
                new TrackUploadUrlsRequest(
                    request.PictureFileType,
                    request.PictureContentType,
                    request.AudioFileType,
                    request.AudioContentType,
                    request.PictureSizeBytes,
                    request.AudioSizeBytes),
                AuthRequirement.Required,
                cancellationToken);

            await http.PutStorageObjectAsync(
                reservation.PictureUploadUrl,
                request.PictureContentType,
                request.PictureContent,
                cancellationToken);
            await http.PutStorageObjectAsync(
                reservation.AudioUploadUrl,
                request.AudioContentType,
                request.AudioContent,
                cancellationToken);

            return await http.PostAsync<Track, CreateTrackRequest>(
                "tracks",
                new CreateTrackRequest(
                    request.Title,
                    reservation.PictureIntentId,
                    reservation.AudioIntentId,
                    request.Tags,
                    request.IsExplicit),
                AuthRequirement.Required,
                cancellationToken);
        }
    }
}
