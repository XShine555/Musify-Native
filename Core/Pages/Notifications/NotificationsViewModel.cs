using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Notifications
{
    public sealed partial class NotificationsViewModel(
        IMusifyApi api,
        SessionState session,
        IErrorReporter errors,
        TimeProvider timeProvider)
        : ObservableObject
    {
        readonly HashSet<Guid> _resolvedInvitations = [];

        int _page;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        public partial IReadOnlyList<NotificationItem> Items { get; private set; } = [];

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasUnread))]
        public partial int UnreadCount { get; private set; }

        [ObservableProperty]
        public partial bool HasMore { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(IsPending))]
        public partial bool IsBusy { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(HasError))]
        public partial string Error { get; private set; } = string.Empty;

        public event Action? PlaylistInvitationAccepted;

        public bool HasUnread => UnreadCount > 0;

        // Only the first page has nothing to show; later operations keep the list on screen.
        public bool IsPending => IsBusy && _page == 0;

        public bool HasError => Error.Length != 0;

        public bool IsEmpty => !IsBusy && Items.Count == 0 && !HasError;

        public void Reset()
        {
            LoadCommand.Cancel();
            RefreshCountCommand.Cancel();
            _resolvedInvitations.Clear();
            _page = 0;
            HasMore = false;
            Items = [];
            UnreadCount = 0;
            Error = string.Empty;
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        async Task RefreshCountAsync(CancellationToken cancellationToken)
        {
            using var lease = session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.UserId == null)
                return;

            try
            {
                var count = await api.Notifications.GetUnreadCountAsync(lease.Token);
                if (lease.IsCurrent && !IsBusy)
                    UnreadCount = count;
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                // This badge belongs to the old session.
            }
            catch (Exception exception)
            {
                if (lease.IsCurrent && !IsBusy)
                {
                    errors.Record(exception, "Load notifications");
                    Error = UserFacingError.Describe(exception);
                }
            }
        }

        [RelayCommand]
        Task LoadAsync(CancellationToken cancellationToken) =>
            RunAsync(lease => ReadAsync(lease, next: false), cancellationToken);

        [RelayCommand]
        Task LoadMoreAsync(CancellationToken cancellationToken) => HasMore
            ? RunAsync(lease => ReadAsync(lease, next: true), cancellationToken)
            : Task.CompletedTask;

        [RelayCommand]
        Task MarkReadAsync(NotificationItem? item, CancellationToken cancellationToken) =>
            item == null || !item.IsUnread ? Task.CompletedTask : RunAsync(async lease =>
            {
                await api.Notifications.MarkReadAsync(item.Notification.Id, lease.Token);
                await ReadAsync(lease, next: false);
            }, cancellationToken);

        [RelayCommand]
        Task MarkAllReadAsync(CancellationToken cancellationToken) => RunAsync(async lease =>
        {
            await api.Notifications.MarkAllReadAsync(lease.Token);
            await ReadAsync(lease, next: false);
        }, cancellationToken);

        [RelayCommand]
        Task AcceptAsync(NotificationItem? item, CancellationToken cancellationToken) =>
            DecideAsync(item, accept: true, cancellationToken);

        [RelayCommand]
        Task RejectAsync(NotificationItem? item, CancellationToken cancellationToken) =>
            DecideAsync(item, accept: false, cancellationToken);

        Task DecideAsync(NotificationItem? item, bool accept, CancellationToken cancellationToken)
        {
            if (item == null || !item.IsInvitation)
                return Task.CompletedTask;

            var notification = item.Notification;
            if (notification.ResourceKind != CoAuthorResource.Track && notification.ResourceKind != CoAuthorResource.Playlist)
                return Task.CompletedTask;

            return RunAsync(async lease =>
            {
                var isGone = false;
                if (!_resolvedInvitations.Contains(notification.Id))
                {
                    try
                    {
                        if (accept)
                            await api.CoAuthors.AcceptAsync(notification.ResourceKind, notification.ResourceId, lease.Token);
                        else
                            await api.CoAuthors.RejectAsync(notification.ResourceKind, notification.ResourceId, lease.Token);
                    }
                    catch (MusifyApiException exception) when (exception.StatusCode == HttpStatusCode.NotFound || exception.StatusCode == HttpStatusCode.Conflict)
                    {
                        isGone = true;
                    }

                    lease.ThrowIfStale();
                    _resolvedInvitations.Add(notification.Id);
                    if (!isGone && accept && notification.ResourceKind == CoAuthorResource.Playlist)
                        PlaylistInvitationAccepted?.Invoke();
                }

                await api.Notifications.MarkReadAsync(notification.Id, lease.Token);
                await ReadAsync(lease, next: false);
                if (isGone)
                    Error = UiText.InvitationUnavailable;
            }, cancellationToken);
        }

        async Task ReadAsync(SessionLease lease, bool next)
        {
            var number = next ? _page + 1 : 1;
            var result = await api.Notifications.GetNotificationsAsync(number, lease.Token);
            lease.ThrowIfStale();
            var items = result.Items.Select(item => new NotificationItem(item, _resolvedInvitations.Contains(item.Id), timeProvider)).ToArray();
            Items = next ? [.. Items, .. items] : items;
            _page = number;
            HasMore = result.HasNextPage;
            var count = await api.Notifications.GetUnreadCountAsync(lease.Token);
            lease.ThrowIfStale();
            UnreadCount = count;
        }

        async Task RunAsync(Func<SessionLease, Task> operation, CancellationToken cancellationToken)
        {
            if (IsBusy)
                return;

            using var lease = session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.UserId == null)
                return;

            IsBusy = true;
            Error = string.Empty;
            try
            {
                await operation(lease);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                // The operation is scoped to the current account.
            }
            catch (Exception exception)
            {
                if (lease.IsCurrent)
                {
                    errors.Record(exception, "Update notifications");
                    Error = UserFacingError.Describe(exception);
                }
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
