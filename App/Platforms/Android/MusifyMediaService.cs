using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Media3.Session;
using Musify.Native.Core.Localization;
using NativeApplication = Musify.Native.App.App;

namespace Musify.Native.Platforms.Android
{
    [Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
    public sealed class MusifyMediaService : MediaSessionService
    {
        const string ChannelId = "musify-playback";

        MediaSession? _session;

        public override void OnCreate()
        {
            base.OnCreate();
            CreateChannel();
            SetMediaNotificationProvider(CreateNotificationProvider());

            _session = FindSession();
            if (_session == null)
                StopSelf();
            else
                AddSession(_session);
        }

        public override MediaSession? OnGetSession(MediaSession.ControllerInfo? controllerInfo) => _session;

        public override void OnDestroy()
        {
            if (_session != null)
                RemoveSession(_session);

            _session = null;
            base.OnDestroy();
        }

        static MediaSession? FindSession() =>
            Avalonia.Application.Current is NativeApplication app && app.MediaSession is AndroidMediaSessionPresenter presenter
                ? presenter.Session
                : null;

        DefaultMediaNotificationProvider CreateNotificationProvider()
        {
            var builder = new DefaultMediaNotificationProvider.Builder(this);
            builder.SetChannelId(ChannelId);
            var provider = builder.Build()
                ?? throw new InvalidOperationException("The media notification provider could not be created.");
            provider.SetSmallIcon(Resource.Drawable.musify);

            return provider;
        }

        void CreateChannel()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(26)
                || GetSystemService(NotificationService) is not NotificationManager manager)
                return;

            var channel = new NotificationChannel(ChannelId, UiText.PlayBackControlsChannelName, NotificationImportance.Low)
            {
                Description = UiText.PlayBackControlsChannelDescription
            };
            channel.SetShowBadge(false);
            manager.CreateNotificationChannel(channel);
        }
    }
}
