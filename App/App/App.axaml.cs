using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Microsoft.Extensions.Configuration;
using Musify.Native.Core.Authentication;
using Musify.Native.Core.PlayBack.MediaSession;
using Musify.Native.Core.Services.Appearance;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Styles;

namespace Musify.Native.App
{
    public partial class App : Application
    {
        StartupResult? _startup;

        public IAuthenticationRedirectFlow? AuthenticationRedirect =>
            _startup is StartupResult.Started started ? started.AuthenticationRedirect : null;

        public IMediaSessionPresenter? MediaSession =>
            _startup is StartupResult.Started started ? started.MediaSession : null;

        public bool AreAnimationsEnabled { get; } = MotionSettings.ReadSystemPreference();

        public virtual bool ArePageTransitionsEnabled => AreAnimationsEnabled;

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
            var result = Startup(configuration);

            if (result is StartupResult.Started started)
            {
                ApplyTheme(started.Theme);
                using var icon = AssetLoader.Open(new Uri("avares://Musify.Native/Assets/Icons/Musify.ico"));
                return new MainWindow(started.Composition) { Icon = new WindowIcon(icon) };
            }

            if (result is StartupResult.Misconfigured misconfigured)
                return new SetupWindow(SetupComposition.Create(misconfigured));

            throw new InvalidOperationException("Unknown startup result.");
        }

        Control CreateMobileRoot(IConfiguration configuration)
        {
            var result = Startup(configuration);

            if (result is StartupResult.Started started)
            {
                ApplyTheme(started.Theme);
                return new MainView(started.Composition);
            }

            if (result is StartupResult.Misconfigured misconfigured)
                return new SetupView(SetupComposition.Create(misconfigured).ViewModel);

            throw new InvalidOperationException("Unknown startup result.");
        }

        StartupResult Startup(IConfiguration configuration) =>
            _startup ??= AppComposition.TryCreate(configuration);

        void ApplyTheme(AppearanceTheme theme) =>
            RequestedThemeVariant = theme == AppearanceTheme.Light ? ThemeVariant.Light : ThemeVariant.Dark;
    }
}
