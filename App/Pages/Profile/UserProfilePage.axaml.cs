using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Musify.Native.Core.Pages.Profile;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Profile
{
    public partial class UserProfilePage : View<UserProfilePageViewModel>
    {
        UserProfilePageViewModel? _observedViewModel;

        public UserProfilePage()
        {
            InitializeComponent();
            DataContextChanged += (_, _) => BindViewModel();
            AttachedToVisualTree += (_, _) => BindViewModel();

            DetachedFromVisualTree += (_, _) => UnbindViewModel();
        }

        void BindViewModel()
        {
            UnbindViewModel();
            _observedViewModel = ViewModel;

            if (_observedViewModel == null)
                return;

            _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
            _observedViewModel.Activate();
        }

        void UnbindViewModel()
        {
            if (_observedViewModel == null)
                return;

            _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _observedViewModel.Deactivate();
            _observedViewModel = null;
        }

        void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(UserProfilePageViewModel.ShowAllSongs))
                ProfileScroll.Offset = new Vector(0, 0);
        }
    }
}
