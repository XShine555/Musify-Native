using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed class BackNavigationRestorer : IDisposable
    {
        readonly INavigationService _navigation;

        readonly LibraryViewModel _library;

        readonly ViewedProfileViewModel _profile;

        readonly BackgroundWork _background;

        public BackNavigationRestorer(
            INavigationService navigation,
            LibraryViewModel library,
            ViewedProfileViewModel profile,
            BackgroundWork background)
        {
            _navigation = navigation;
            _library = library;
            _profile = profile;
            _background = background;
            _navigation.ReturnedTo += OnReturnedTo;
        }

        public void Dispose() => _navigation.ReturnedTo -= OnReturnedTo;

        void OnReturnedTo(NavigationTarget target)
        {
            if (target is CollectionTarget collectionTarget)
                RestoreCollection(collectionTarget.Collection);
            else if (target is UserProfileTarget profileTarget)
                RestoreProfile(profileTarget.UserId);
        }

        void RestoreCollection(CollectionViewModel collection)
        {
            if (_library.TryRestoreCollection(collection))
                _background.Run(_library.ReloadSelectedCollectionAsync, "Reload the restored collection");
        }

        void RestoreProfile(string userId)
        {
            if (_profile.ProfileUser?.Id != userId)
                _background.Run(token => _profile.RestoreUserProfileAsync(userId, token), "Reload the restored profile");
        }
    }
}
