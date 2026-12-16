using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Microsoft.Extensions.Configuration;
using Musify.Native.Core.Services.Appearance;
using Musify.Native.Core.Services.Authentication;
using Musify.Native.Services;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shell;
using Musify.Native.Styles;

namespace Musify.Native.App
{
    public partial class App : Application
    {
        // One flow per app run: the platform callback entry point and the sign-in service share this instance.
        public IAuthenticationRedirectFlow AuthenticationRedirectFlow { get; } =
            AuthenticationRedirectFlowFactory.Create();

        public bool AreAnimationsEnabled { get; } = MotionSettings.ReadSystemPreference();

        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
            if (AreAnimationsEnabled)
                Styles.Add(new MotionStyles());

            SmoothWheelScroll.Register();

            Control.LoadedEvent.AddClassHandler<TopLevel>((root, _) =>
                TextOptions.SetTextRenderingMode(root, TextRenderingMode.Antialias));
        }

        public override void OnFrameworkInitializationCompleted()
        {
            var configuration = AppConfiguration.Build();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = CreateDesktopWindow(configuration);
            }
            else if (ApplicationLifetime is IActivityApplicationLifetime activity)
            {
                activity.MainViewFactory = () => CreateMobileRoot(configuration);
            }

            base.OnFrameworkInitializationCompleted();
        }

        Window CreateDesktopWindow(IConfiguration configuration)
        {
            var result = AppComposition.TryCreate(configuration, AuthenticationRedirectFlow);

            if (result is StartUpResult.Started started)
            {
                ApplyTheme(started.Theme);
                using var icon = Avalonia.Platform.AssetLoader.Open(new Uri("avares://Musify.Native/Assets/Icons/Musify.ico"));
                return new MainWindow(started.Composition) { Icon = new WindowIcon(icon) };
            }

            if (result is StartUpResult.Misconfigured misconfigured)
                return new SetupWindow(SetUpComposition.Create(misconfigured));

            throw new InvalidOperationException("Unknown startup result.");
        }

        Control CreateMobileRoot(IConfiguration configuration)
        {
            var result = AppComposition.TryCreate(configuration, AuthenticationRedirectFlow);

            if (result is StartUpResult.Started started)
            {
                ApplyTheme(started.Theme);
                return new MainView(started.Composition);
            }

            if (result is StartUpResult.Misconfigured misconfigured)
                return new SetupView(SetUpComposition.Create(misconfigured).ViewModel);

            throw new InvalidOperationException("Unknown startup result.");
        }

        void ApplyTheme(AppearanceTheme theme) =>
            RequestedThemeVariant = theme == AppearanceTheme.Light ? ThemeVariant.Light : ThemeVariant.Dark;
    }
}
