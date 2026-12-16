using Microsoft.Extensions.Time.Testing;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Notifications;
using Musify.Native.Core.Pages.Notifications;

namespace Musify.Native.Core.Tests.Pages.Notifications
{
    public sealed class NotificationItemTests
    {
        static readonly DateTime _createdAt = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

        static NotificationItem CreateItem(FakeTimeProvider time) => new NotificationItem(
            new Notification(
                Guid.NewGuid(),
                NotificationType.CoAuthorInvitationReceived,
                "actor",
                "Actor",
                CoAuthorResource.Track,
                Guid.NewGuid(),
                "Song",
                _createdAt,
                null),
            IsResolved: false,
            time);

        [Fact]
        public void MetaFollowsTheTimeOfTheProvider()
        {
            var time = new FakeTimeProvider(new DateTimeOffset(_createdAt));
            var item = CreateItem(time);

            Assert.StartsWith(UiText.JustNow, item.Meta, StringComparison.Ordinal);

            time.Advance(TimeSpan.FromDays(2));

            Assert.Equal(item.Describe(_createdAt.AddDays(2)), item.Meta);
            Assert.DoesNotContain(UiText.JustNow, item.Meta, StringComparison.Ordinal);
        }
    }
}
