using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.ViewModels
{
    public interface ITrackUploader
    {
        // Returns the reason the upload failed, or null when it succeeded.
        Task<string?> UploadAsync(TrackUploadRequest request, CancellationToken cancellationToken);
    }
}
