using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Native.Shell;

namespace Native.App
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
            var desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            var activity = ApplicationLifetime as IActivityApplicationLifetime;
            if (desktop != null)
            {
                desktop.MainWindow = new MainWindow(AppComposition.CreateDefault());
            }
            else if (activity != null)
            {
                activity.MainViewFactory = () => new MainView(AppComposition.CreateDefault());
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
