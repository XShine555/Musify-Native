using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed class EditorNavigation
    {
        readonly INavigationService _navigation;

        NavigationTarget _returnTarget = new NavigationTarget(NativeRoute.Library);

        public EditorNavigation(INavigationService navigation)
        {
            _navigation = navigation;

            UploadCommand = new RelayCommand(
                () => Open(NativeRoute.Upload, new NavigationTarget(NativeRoute.Music)));
            ReturnCommand = new RelayCommand(() => _navigation.Navigate(_returnTarget, recordHistory: false));
        }

        public IRelayCommand UploadCommand { get; }

        public IRelayCommand ReturnCommand { get; }

        public void Open(NativeRoute editor, NavigationTarget returnTarget)
        {
            _returnTarget = returnTarget;
            _navigation.Navigate(editor, recordHistory: true);
        }
    }
}
