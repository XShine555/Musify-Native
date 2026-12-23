using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Avalonia.Android;

namespace Musify.Native.Platforms.Android
{
    [Activity(
        Label = "Musify",
        Theme = "@style/Theme.AppCompat.NoActionBar",
        MainLauncher = true,
        LaunchMode = LaunchMode.SingleTop,
        ConfigurationChanges = ConfigChanges.Orientation
            | ConfigChanges.ScreenSize
            | ConfigChanges.SmallestScreenSize
            | ConfigChanges.ScreenLayout
            | ConfigChanges.Density
            | ConfigChanges.Keyboard
            | ConfigChanges.KeyboardHidden
            | ConfigChanges.Navigation
            | ConfigChanges.UiMode)]
    [IntentFilter(new[] { Intent.ActionView },
        Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
        DataScheme = "com.musify.app", DataHost = "oauth", DataPath = "/callback")]
    public class MainActivity : AvaloniaMainActivity
    {
        const int NotificationPermissionRequestCode = 1;

        const string NotificationPermission = "android.permission.POST_NOTIFICATIONS";

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            CompleteAuthentication(Intent);
            RequestNotificationPermission();
        }

        void RequestNotificationPermission()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(33)
                || CheckSelfPermission(NotificationPermission) == Permission.Granted)
                return;

            RequestPermissions([NotificationPermission], NotificationPermissionRequestCode);
        }

        protected override void OnNewIntent(Intent? intent)
        {
            base.OnNewIntent(intent);
            CompleteAuthentication(intent);
        }

        static void CompleteAuthentication(Intent? intent)
        {
            if (!System.Uri.TryCreate(intent?.DataString, System.UriKind.Absolute, out var callback))
                return;

            if (global::Avalonia.Application.Current is Musify.Native.App.App app
                && app.AuthenticationRedirectFlow is AndroidAuthenticationRedirectFlow flow)
                flow.HandleCallback(callback);
        }
    }
}
