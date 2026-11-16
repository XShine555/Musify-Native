using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Core.Features.Editors;

/// <summary>
/// Owns one upload session: the drafts chosen on the upload page and their publishing.
/// The batch is bound to the account that created it; publishing for another account is refused.
/// </summary>
public sealed class UploadViewModel
{
    public UploadViewModel(LibraryViewModel library)
    {
        var ownerId = library.CurrentAccountId;
        Batch = new UploadBatchViewModel(async request =>
        {
            if (ownerId is null || ownerId != library.CurrentAccountId) return "Sign in to the account that selected these files.";
            await library.UploadTrackAsync(request, navigateToMusic: false);
            return library.HasError ? library.ErrorMessage : ownerId != library.CurrentAccountId ? "The account changed during upload." : null;
        });
    }

    public UploadBatchViewModel Batch { get; }
}
