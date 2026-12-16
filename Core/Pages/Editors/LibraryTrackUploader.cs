using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    // Uploads for the account that selected the files, and for no other one.
    sealed class LibraryTrackUploader(LibraryViewModel library, string? ownerId) : ITrackUploader
    {
        public async Task<string?> UploadAsync(TrackUploadRequest request, CancellationToken cancellationToken)
        {
            if (ownerId == null || ownerId != library.CurrentAccountId)
                return UiText.SignInToAccountThatSelectedFiles;

            await library.UploadTrackAsync(request, cancellationToken);

            if (library.HasError)
                return library.ErrorMessage;

            return ownerId != library.CurrentAccountId ? UiText.AccountChangedDuringUpload : null;
        }
    }
}
