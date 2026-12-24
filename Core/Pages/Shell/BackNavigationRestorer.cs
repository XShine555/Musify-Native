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

        readonly LibraryCatalog _catalog;

        readonly CollectionBrowser _browser;

        readonly ViewedProfileViewModel _profile;

        readonly BackgroundWork _background;

        public BackNavigationRestorer(
            INavigationService navigation,
            LibraryCatalog catalog,
            CollectionBrowser browser,
            ViewedProfileViewModel profile,
            BackgroundWork background)
        {
            _navigation = navigation;
            _catalog = catalog;
            _browser = browser;
            _profile = profile;
            _background = background;
            _navigation.ReturnedTo += OnReturnedTo;
        }

        public void Dispose() => _navigation.ReturnedTo -= OnReturnedTo;

        void OnReturnedTo(NavigationTarget target)
        {
            if (target is CollectionTarget collectionTarget)
                RestoreCollection(collectionTarget);
            else if (target is UserProfileTarget profileTarget)
                RestoreProfile(profileTarget.UserId);
        }

        void RestoreCollection(CollectionTarget target)
        {
            if (_browser.Selected != null && new CollectionTarget(_browser.Selected) == target)
                return;

            var listed = _catalog.Playlists
                .Concat(_catalog.Albums)
                .FirstOrDefault(item => new CollectionTarget(item) == target);
            _browser.Select(listed ?? target.Collection);
            _background.Run(_browser.ReloadSelectedAsync, "Reload the restored collection");
        }

        void RestoreProfile(string userId)
        {
            if (_profile.ProfileUser?.Id != userId)
                _background.Run(token => _profile.RestoreUserProfileAsync(userId, token), "Reload the restored profile");
        }
    }
}
