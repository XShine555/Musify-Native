using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.ViewModels
{
    public interface ITrackUploader
    {
        Task<string?> UploadAsync(TrackUploadRequest request, CancellationToken cancellationToken);
    }
}
