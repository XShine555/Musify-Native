using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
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
        IErrorReporter errors,
        TimeProvider time)
        : ObservableObject
    {
        const int RecentActivityLimit = 3;

        readonly LatestRequest _request = new LatestRequest(session, time);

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
        [NotifyPropertyChangedFor(nameof(IsReady), nameof(ShowSkeleton))]
        public partial AdminStorageSummary? Storage { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoActivity), nameof(IsReady), nameof(ShowSkeleton))]
        public partial bool IsLoading { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasNoActivity), nameof(IsReady))]
        public partial bool HasLoadError { get; private set; }

        [ObservableProperty]
        public partial string LoadError { get; private set; } = string.Empty;

        public bool IsReady => !HasLoadError && Storage != null;

        public bool ShowSkeleton => IsLoading && Storage == null;

        public bool HasNoActivity => IsReady && RecentActivity.Count == 0;

        public void Activate() => background.Run(LoadAsync, "Load administration overview");

        public void Deactivate()
        {
            _request.Cancel();
            IsLoading = false;
        }

        [RelayCommand]
        void ViewActivity() => navigation.Navigate(NativeRoute.AdminActivity, recordHistory: true);

        [RelayCommand]
        Task RetryAsync(CancellationToken cancellationToken) =>
            IsLoading ? Task.CompletedTask : LoadAsync(cancellationToken);

        async Task LoadAsync(CancellationToken cancellationToken)
        {
            if (session.CurrentUser?.IsAdministrator != true)
                return;

            IsLoading = true;
            HasLoadError = false;
            LoadError = string.Empty;

            var result = await _request.RunAsync((_, token) => ShowOverviewAsync(token), TimeSpan.Zero, cancellationToken);
            if (!result.IsLatest)
                return;

            IsLoading = false;
            if (result.Error == null)
                return;

            errors.Record(result.Error, "Load administration overview");
            LoadError = UserFacingError.Describe(result.Error);
            HasLoadError = true;
        }

        async Task ShowOverviewAsync(CancellationToken cancellationToken)
        {
            var overviewTask = api.Admin.GetOverviewAsync(cancellationToken);
            var storageTask = api.Admin.GetStorageUsageAsync(cancellationToken);
            await Task.WhenAll(overviewTask, storageTask);
            cancellationToken.ThrowIfCancellationRequested();

            var overview = await overviewTask;
            SongsText = AdminDisplayFormat.Count(overview.TrackCount);
            PlaylistsText = AdminDisplayFormat.Count(overview.PlaylistCount);
            AlbumsText = AdminDisplayFormat.Count(overview.AlbumCount);
            RecentActivity = AdminActivityItem.CreateAll(overview.RecentActivity).Take(RecentActivityLimit).ToArray();
            Storage = new AdminStorageSummary(await storageTask);
        }
    }
}
