using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Media.Session;
using Android.OS;
using Musify.Native.Core.Localization;
using Musify.Native.Core.PlayBack.MediaSession;

namespace Musify.Native.Platforms.Android
{
    // Builds the media notification shown while this device plays. The presenter and the foreground service both
    // use it, so the service can start in the foreground even when the presenter has not posted a notification
    // (for example when notifications are denied).
    public sealed class MediaNotificationFactory
    {
        public const int NotificationId = 7101;

        public const string ActionPlay = "com.musify.app.action.PLAY";

        public const string ActionPause = "com.musify.app.action.PAUSE";

        public const string ActionNext = "com.musify.app.action.NEXT";

        public const string ActionPrevious = "com.musify.app.action.PREVIOUS";

        public const string ActionDismissed = "com.musify.app.action.DISMISSED";

        const string ChannelId = "musify-playback";

        const double BackgroundDarkening = 0.55;

        readonly Context _context;

        public MediaNotificationFactory(Context context)
        {
            _context = context;
        }

        public void EnsureChannel()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(26))
                return;

            var manager = GetManager();
            var channel = new NotificationChannel(ChannelId, UiText.PlayBackControlsChannelName, NotificationImportance.Low)
            {
                Description = UiText.PlayBackControlsChannelDescription
            };
            channel.SetShowBadge(false);
            manager.CreateNotificationChannel(channel);
        }

        public NotificationManager GetManager() =>
            _context.GetSystemService(Context.NotificationService) as NotificationManager
            ?? throw new InvalidOperationException("The notification service is not available.");

        public Notification BuildStartup()
        {
            EnsureChannel();

            var builder = CreateBuilder();
            builder.SetContentTitle(UiText.Musify);
            builder.SetOngoing(true);

            return Finish(builder);
        }

        public Notification Build(MediaSessionState state, Bitmap? cover, MediaSession.Token token)
        {
            EnsureChannel();

            var style = new Notification.MediaStyle();
            style.SetMediaSession(token);
            style.SetShowActionsInCompactView(0, 1, 2);

            var builder = CreateBuilder();
            builder.SetContentTitle(state.Title);
            builder.SetContentText(state.Artist);
            builder.SetOngoing(state.IsPlaying);
            builder.SetDeleteIntent(CreateActionIntent(ActionDismissed));
            builder.AddAction(CreateAction(global::Android.Resource.Drawable.IcMediaPrevious, UiText.PreviousTrack, ActionPrevious));
            builder.AddAction(state.IsPlaying
                ? CreateAction(global::Android.Resource.Drawable.IcMediaPause, UiText.Pause, ActionPause)
                : CreateAction(global::Android.Resource.Drawable.IcMediaPlay, UiText.Play, ActionPlay));
            builder.AddAction(CreateAction(global::Android.Resource.Drawable.IcMediaNext, UiText.NextTrack, ActionNext));
            builder.SetStyle(style);

            if (cover != null)
            {
                builder.SetLargeIcon(cover);

                // Before Android 13 the notification cannot draw the picture itself, so it is tinted with the cover color.
                if (OperatingSystem.IsAndroidVersionAtLeast(26))
                {
                    builder.SetColor(GetBackgroundColor(cover));
                    builder.SetColorized(true);
                }
            }

            return Finish(builder);
        }

        // The average cover color, darkened so the white notification text stays readable.
        static int GetBackgroundColor(Bitmap cover)
        {
            using var pixel = Bitmap.CreateScaledBitmap(cover, 1, 1, true);
            var average = pixel?.GetPixel(0, 0) ?? 0;
            var red = (int)(((average >> 16) & 0xFF) * BackgroundDarkening);
            var green = (int)(((average >> 8) & 0xFF) * BackgroundDarkening);
            var blue = (int)((average & 0xFF) * BackgroundDarkening);

            return Color.Rgb(red, green, blue).ToArgb();
        }

        static Notification Finish(Notification.Builder builder) =>
            builder.Build() ?? throw new InvalidOperationException("The media notification could not be built.");

        Notification.Builder CreateBuilder()
        {
            var builder = OperatingSystem.IsAndroidVersionAtLeast(26)
                ? new Notification.Builder(_context, ChannelId)
                : new Notification.Builder(_context);

            builder.SetSmallIcon(_context.ApplicationInfo?.Icon ?? 0);
            builder.SetShowWhen(false);
            builder.SetCategory(Notification.CategoryTransport);
            builder.SetVisibility(NotificationVisibility.Public);

            var launchIntent = _context.PackageManager?.GetLaunchIntentForPackage(_context.PackageName ?? string.Empty);

            if (launchIntent != null)
                builder.SetContentIntent(PendingIntent.GetActivity(
                    _context,
                    0,
                    launchIntent,
                    PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent));

            return builder;
        }

        Notification.Action CreateAction(int iconResource, string title, string action) =>
            new Notification.Action.Builder(
                Icon.CreateWithResource(_context, iconResource),
                title,
                CreateActionIntent(action)).Build()
            ?? throw new InvalidOperationException("The notification action could not be built.");

        PendingIntent CreateActionIntent(string action)
        {
            var intent = new Intent(action).SetPackage(_context.PackageName);

            return PendingIntent.GetBroadcast(
                _context,
                0,
                intent,
                PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)
                ?? throw new InvalidOperationException("The notification action could not be created.");
        }
    }
}
