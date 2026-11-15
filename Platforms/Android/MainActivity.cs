using Android.App;
using Android.Content.PM;
using Avalonia.Android;
using Android.Content;
using Android.OS;
using Native.Services;

namespace Native.Platforms.Android;

[Activity(
    Label = "Musify",
    Theme = "@android:style/Theme.Material.Light.NoActionBar",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
[IntentFilter(new[] { Intent.ActionView },
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataScheme = "com.musify.app", DataHost = "oauth", DataPath = "/callback")]
public class MainActivity : AvaloniaMainActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        CompleteAuthentication(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        CompleteAuthentication(intent);
    }

    private static void CompleteAuthentication(Intent? intent)
    {
        if (System.Uri.TryCreate(intent?.DataString, System.UriKind.Absolute, out var callback))
        {
            AuthenticationService.HandleCallback(callback);
        }
    }
}
