using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Pages.Shell
{
    // Who is signed in, as the shell shows it, and the commands to change that.
    public sealed class AccountViewModel : ObservableObject
    {
        readonly SessionState _session;

        public AccountViewModel(
            SessionState session,
            SessionCoordinator coordinator,
            ILoadingScope loading,
            BackgroundWork background)
        {
            _session = session;

            RefreshCommand = new AsyncRelayCommand(
                () => coordinator.InitializeAsync(background.ApplicationLifetime),
                () => !loading.IsLoading);
            SignInCommand = new AsyncRelayCommand(
                () => coordinator.SignInAsync(background.ApplicationLifetime),
                () => !loading.IsLoading && CanSignIn);
            SignOutCommand = new AsyncRelayCommand(
                () => coordinator.SignOutAsync(background.ApplicationLifetime),
                () => !loading.IsLoading && _session.IsConfigured);

            loading.LoadingChanged += NotifyCommandsChanged;
            coordinator.AccountChanged += NotifyAccountChanged;
        }

        public string DisplayName => _session.CurrentUser?.Name ?? string.Empty;

        public string Initials => NameInitials.FromName(DisplayName);

        public bool IsSignedIn => _session.CurrentUser != null;

        // Only decides what the app shows; the API authorizes every administration request on its own.
        public bool IsAdministrator => _session.CurrentUser?.IsAdministrator == true;

        public string AccountName => _session.AccountName;

        public bool CanSignIn => _session.IsConfigured;

        public AsyncRelayCommand RefreshCommand { get; }

        public AsyncRelayCommand SignInCommand { get; }

        public AsyncRelayCommand SignOutCommand { get; }

        void NotifyAccountChanged()
        {
            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(Initials));
            OnPropertyChanged(nameof(IsSignedIn));
            OnPropertyChanged(nameof(IsAdministrator));
            OnPropertyChanged(nameof(AccountName));
            OnPropertyChanged(nameof(CanSignIn));
            NotifyCommandsChanged();
        }

        void NotifyCommandsChanged()
        {
            RefreshCommand.NotifyCanExecuteChanged();
            SignInCommand.NotifyCanExecuteChanged();
            SignOutCommand.NotifyCanExecuteChanged();
        }
    }
}
