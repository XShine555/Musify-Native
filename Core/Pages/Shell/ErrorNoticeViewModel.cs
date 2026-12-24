using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Services.Navigation;

namespace Musify.Native.Core.Pages.Shell
{
    public sealed partial class ErrorNoticeViewModel : ObservableObject
    {
        readonly IErrorReporter _errors;

        readonly INavigationService _navigation;

        public ErrorNoticeViewModel(IErrorReporter errors, INavigationService navigation)
        {
            _errors = errors;
            _navigation = navigation;

            _errors.ErrorChanged += Refresh;
            _navigation.NavigationRequested += OnNavigationRequested;
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsVisible))]
        public partial string Message { get; private set; } = string.Empty;

        public bool IsVisible => Message.Length > 0;

        [RelayCommand]
        void Dismiss() => _errors.Clear();

        void OnNavigationRequested(NativeRoute route)
        {
            _errors.Clear();
            Refresh();
        }

        void Refresh() =>
            Message = _errors.HasError && !ShowsItsOwnErrors(_navigation.CurrentRoute)
                ? _errors.ErrorMessage
                : string.Empty;

        static bool ShowsItsOwnErrors(NativeRoute route) =>
            route == NativeRoute.PlaylistEditor
            || route == NativeRoute.TrackEditor
            || route == NativeRoute.AlbumEditor
            || route == NativeRoute.Upload;
    }
}
