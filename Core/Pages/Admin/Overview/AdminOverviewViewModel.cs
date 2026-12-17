using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Admin.Activity;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Overview
{
    public sealed partial class AdminOverviewViewModel(
        IMusifyApi api,
        SessionState session,
        BackgroundWork background,
        INavigationService navigation,
        IErrorReporter errors)
        : ObservableObject
    {
        const int RecentActivityLimit = 3;

        CancellationTokenSource? _request;

        [ObservableProperty]
        public partial string SongsText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string PlaylistsText { get; private set; } = string.Empty;

        [ObservableProperty]
        public partial string AlbumsText { get; private set; } = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoActivity))]
        public partial IReadOnlyList<AdminActivityItem> RecentActivity { get; private set; } = [];

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsReady))]
        public partial AdminStorageSummary? Storage { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoActivity), nameof(IsReady))]
        public partial bool IsLoading { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoActivity), nameof(IsReady))]
        public partial bool HasLoadError { get; private set; }

        // Kept for diagnostics; the page shows the generic retry message.
        [ObservableProperty]
        public partial string LoadError { get; private set; } = string.Empty;

        public bool IsReady => !IsLoading && !HasLoadError && Storage != null;

        public bool HasNoActivity => IsReady && RecentActivity.Count == 0;

        public void Activate() => background.Run(LoadAsync, "Load administration overview");

        public void Deactivate()
        {
            _request?.Cancel();
            _request = null;
        }

        [RelayCommand]
        void ViewActivity() => navigation.Navigate(NativeRoute.AdminActivity, recordHistory: true);

        [RelayCommand]
        Task RetryAsync(CancellationToken cancellationToken) =>
            IsLoading ? Task.CompletedTask : LoadAsync(cancellationToken);

        async Task LoadAsync(CancellationToken cancellationToken)
        {
            _request?.Cancel();
            using var lease = session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.User?.IsAdministrator != true)
                return;

            using var request = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            _request = request;
            IsLoading = true;
            HasLoadError = false;

            try
            {
                var overviewTask = api.Admin.GetOverviewAsync(request.Token);
                var storageTask = api.Admin.GetStorageUsageAsync(request.Token);
                await Task.WhenAll(overviewTask, storageTask);
                lease.ThrowIfStale();
                var overview = await overviewTask;
                var storage = await storageTask;

                SongsText = AdminDisplayFormat.Count(overview.TrackCount);
                PlaylistsText = AdminDisplayFormat.Count(overview.PlaylistCount);
                AlbumsText = AdminDisplayFormat.Count(overview.AlbumCount);
                RecentActivity = AdminActivityItem.CreateAll(overview.RecentActivity).Take(RecentActivityLimit).ToArray();
                Storage = new AdminStorageSummary(storage);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested || !lease.IsCurrent)
            {
                // The overview was left or belongs to another account.
            }
            catch (Exception exception)
            {
                if (!request.IsCancellationRequested && lease.IsCurrent)
                {
                    errors.Record(exception, "Load administration overview");
                    LoadError = UserFacingError.Describe(exception);
                    HasLoadError = true;
                }
            }
            finally
            {
                if (ReferenceEquals(_request, request))
                {
                    _request = null;
                    IsLoading = false;
                }
            }
        }
    }
}
