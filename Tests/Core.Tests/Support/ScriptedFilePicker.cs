using System.Runtime.CompilerServices;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class ScriptedFilePicker(IReadOnlyList<UploadAsset> audioFiles, Exception? failure) : IFilePickerService
    {
        public async IAsyncEnumerable<UploadAsset> PickAudioFilesAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var file in audioFiles)
            {
                await Task.Yield();
                yield return file;
            }

            if (failure != null)
                throw failure;
        }

        public Task<UploadAsset?> PickImageAsync(ImagePickerPurpose purpose, CancellationToken cancellationToken) =>
            Task.FromResult<UploadAsset?>(null);
    }
}
