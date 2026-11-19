using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Musify.Native.Shell;

namespace Musify.Native.App
{
    public partial class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
            // Apply the web's grayscale text edges to windows and detached popup roots.
            Control.LoadedEvent.AddClassHandler<TopLevel>((root, _) =>
                TextOptions.SetTextRenderingMode(root, TextRenderingMode.Antialias));
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = new MainWindow(AppComposition.CreateDefault());
            }
            else if (ApplicationLifetime is IActivityApplicationLifetime activity)
            {
                activity.MainViewFactory = () => new MainView(AppComposition.CreateDefault());
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
