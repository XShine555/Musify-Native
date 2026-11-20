using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Api
{
    public interface IUploadsApi
    {
        Task<UploadReservation> ReservePlaylistPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken
        );

        Task<UploadReservation> ReserveTrackPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken
        );

        Task<UploadReservation> ReserveAlbumPictureAsync(
            PictureUploadRequest request,
            CancellationToken cancellationToken
        );

        Task UploadPictureAsync(
            UploadReservation reservation,
            Stream content,
            CancellationToken cancellationToken
        );

        Task<Track> UploadTrackAsync(
            TrackUploadRequest request,
            CancellationToken cancellationToken
        );
    }
}
