using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Api.Endpoints
{
    public sealed class UploadsApi : IUploadsApi
    {
        readonly MusifyApiHttp _http;

        internal UploadsApi(MusifyApiHttp http) => _http = http;

        public Task<UploadReservation> ReservePlaylistPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken) =>
            _http.PostAsync<UploadReservation, PictureUploadRequest>(
                "playlists/upload-picture",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<UploadReservation> ReserveTrackPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken) =>
            _http.PostAsync<UploadReservation, PictureUploadRequest>(
                "tracks/upload-picture",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task<UploadReservation> ReserveAlbumPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken) =>
            _http.PostAsync<UploadReservation, PictureUploadRequest>(
                "albums/upload-picture",
                request,
                AuthRequirement.Required,
                cancellationToken);

        public Task UploadPictureAsync(
            UploadReservation reservation,
            Stream content,
            CancellationToken cancellationToken) =>
            _http.PutStorageObjectAsync(reservation.UploadUrl, reservation.ContentType, content, cancellationToken);

        public async Task<Track> UploadTrackAsync(TrackUploadRequest request, CancellationToken cancellationToken)
        {
            var reservation = await _http.PostAsync<TrackUploadUrls, TrackUploadUrlsRequest>(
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

            await _http.PutStorageObjectAsync(
                reservation.PictureUploadUrl,
                request.PictureContentType,
                request.PictureContent,
                cancellationToken);
            await _http.PutStorageObjectAsync(
                reservation.AudioUploadUrl,
                request.AudioContentType,
                request.AudioContent,
                cancellationToken);

            return await _http.PostAsync<Track, CreateTrackRequest>(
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
