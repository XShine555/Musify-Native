using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Library
{
    // Albums carry only their owner's id. The names the app already knows are the signed-in user and the profile on screen.
    public sealed class ArtistNameDirectory(SessionState session) : IArtistNames
    {
        UserProfile? _viewedProfile;

        public void ShowProfile(UserProfile? profile) => _viewedProfile = profile;

        public string? ArtistNameFor(string ownerId)
        {
            if (_viewedProfile != null && _viewedProfile.Id == ownerId)
                return _viewedProfile.Name;

            return session.CurrentUser?.Id == ownerId ? session.AccountName : null;
        }
    }
}
