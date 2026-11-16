using Native.Core.Models;

namespace Native.Core.Services;

public interface IFilePickerService
{
    IAsyncEnumerable<UploadAsset> PickAudioFilesAsync(CancellationToken cancellationToken = default);

    Task<UploadAsset?> PickImageAsync(ImagePickerPurpose purpose, CancellationToken cancellationToken = default);
}
