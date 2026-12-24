using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Editors
{
    sealed class LibraryTrackUploader(LibraryEdits edits, SessionState session) : ITrackUploader
    {
        readonly string? _ownerId = session.AccountId;

        public async Task<string?> UploadAsync(TrackUploadRequest request, CancellationToken cancellationToken)
        {
            if (_ownerId == null || _ownerId != session.AccountId)
                return UiText.SignInToAccountThatSelectedFiles;

            var outcome = await edits.UploadTrackAsync(request, cancellationToken);

            if (outcome.Error != null)
                return UserFacingError.Describe(outcome.Error);

            return outcome.IsSuccess ? null : UiText.AccountChangedDuringUpload;
        }
    }
}
