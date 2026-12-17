using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace Musify.Native.Platforms.Android
{
    [Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
    public sealed class MusifyMediaService : Service
    {
        public const string ActionDemote = "com.musify.app.action.DEMOTE";

        public override IBinder? OnBind(Intent? intent) => null;

        public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
        {
            if (intent?.Action == ActionDemote)
            {
                Demote();

                return StartCommandResult.NotSticky;
            }

            Promote();

            return StartCommandResult.NotSticky;
        }

        public override void OnDestroy()
        {
            RemoveForeground();
            base.OnDestroy();
        }

        void Promote()
        {
            var factory = new MediaNotificationFactory(this);
            var posted = factory.GetManager()
                .GetActiveNotifications()
                ?.FirstOrDefault(notification => notification.Id == MediaNotificationFactory.NotificationId)
                ?.Notification;
            var notification = posted ?? factory.BuildStartup();

            if (OperatingSystem.IsAndroidVersionAtLeast(29))
                StartForeground(MediaNotificationFactory.NotificationId, notification, ForegroundService.TypeMediaPlayback);
            else
                StartForeground(MediaNotificationFactory.NotificationId, notification);
        }

        void Demote()
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(24))
                StopForeground(StopForegroundFlags.Detach);
        }

        void RemoveForeground()
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(24))
                StopForeground(StopForegroundFlags.Remove);
        }
    }
}
