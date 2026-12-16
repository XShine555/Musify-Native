using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class DelegateTrackUploader(Func<TrackUploadRequest, CancellationToken, Task<string?>> upload)
        : ITrackUploader
    {
        public Task<string?> UploadAsync(TrackUploadRequest request, CancellationToken cancellationToken) =>
            upload(request, cancellationToken);
    }
}
