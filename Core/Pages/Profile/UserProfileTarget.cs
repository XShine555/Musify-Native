using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Core.Pages.Profile
{
    public sealed record UserProfileTarget(string UserId) : NavigationTarget(NativeRoute.UserProfile);
}
