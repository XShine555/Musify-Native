using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    sealed class LibraryTrackUploader(LibraryViewModel library, string? ownerId) : ITrackUploader
    {
        public async Task<string?> UploadAsync(TrackUploadRequest request, CancellationToken cancellationToken)
        {
            if (ownerId == null || ownerId != library.CurrentAccountId)
                return UiText.SignInToAccountThatSelectedFiles;

            var outcome = await library.Edits.UploadTrackAsync(request, cancellationToken);

            if (outcome.Error != null)
                return UserFacingError.Describe(outcome.Error);

            return outcome.IsSuccess ? null : UiText.AccountChangedDuringUpload;
        }
    }
}
