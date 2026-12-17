using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public sealed partial class AdminActionState(SessionState session, IErrorReporter errors) : ObservableObject
    {
        Func<CancellationToken, Task>? _lastAction;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SaveLabel), nameof(DeleteLabel))]
        public partial bool IsBusy { get; private set; }

        public string SaveLabel => IsBusy ? UiText.Saving : UiText.SaveChanges;

        public string DeleteLabel => IsBusy ? UiText.Deleting : UiText.Delete;

        [ObservableProperty]
        public partial bool HasFailed { get; private set; }

        [ObservableProperty]
        public partial string FailureDetail { get; private set; } = string.Empty;

        public async Task RunAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
        {
            if (IsBusy)
                return;

            using var lease = session.Capture(AuthRequirement.Optional, cancellationToken);
            _lastAction = action;
            IsBusy = true;
            HasFailed = false;

            try
            {
                await action(lease.Token);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                errors.Record(exception, "Run administration action");
                FailureDetail = UserFacingError.Describe(exception);
                HasFailed = true;
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        Task RetryAsync(CancellationToken cancellationToken) =>
            _lastAction == null ? Task.CompletedTask : RunAsync(_lastAction, cancellationToken);

        [RelayCommand]
        void DismissFailure() => HasFailed = false;
    }
}
