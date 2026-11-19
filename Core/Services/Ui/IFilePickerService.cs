using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Core.Services.Ui
{
    public interface IFilePickerService
    {
        IAsyncEnumerable<UploadAsset> PickAudioFilesAsync(CancellationToken cancellationToken);

        Task<UploadAsset?> PickImageAsync(ImagePickerPurpose purpose, CancellationToken cancellationToken);
    }
}
