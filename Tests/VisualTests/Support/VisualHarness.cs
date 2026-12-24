using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Core.Tests.Support;
using Musify.Native.Core.ViewModels;
using Musify.Native.Shared.Components.Navigation;

namespace Musify.Native.VisualTests.Support
{
    static class VisualHarness
    {
        internal static void Pump(Window window)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        internal static void RunTimers(TimeSpan duration)
        {
            var frame = new DispatcherFrame();
            DispatcherTimer.RunOnce(() => frame.Continue = false, duration);
            Dispatcher.UIThread.PushFrame(frame);
        }

        internal static Window Show(MainView view, int width)
        {
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            var window = new Window { Width = width, Height = 844, Content = view };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            return window;
        }

        internal static void WaitUntilIdle(TestViewModels viewModel)
        {
            var started = Environment.TickCount64;
            do
            {
                Dispatcher.UIThread.RunJobs();
                if (!viewModel.Shell.IsLoading && !viewModel.Search.IsLoading)
                {
                    Thread.Sleep(40);
                    Dispatcher.UIThread.RunJobs();
                    return;
                }

                Thread.Sleep(5);
            }
            while (Environment.TickCount64 - started < 5000);

            throw new TimeoutException("Visual fixture data did not finish loading.");
        }

        internal static void Navigate(MainView view, int width, string destination)
        {
            if (width <= 1024 && (destination == "Favorites" || destination == "Music" || destination == "Albums"))
            {
                ClickTaggedButton(view.FindControl<BottomNavigation>("NavigationBar")!, "Library");
                if (view.FindControl<ContentControl>("PageHost")?.Content is not UserControl library)
                    throw new InvalidOperationException("Library navigation did not open a page.");

                ClickTaggedButton(library, destination);
                Dispatcher.UIThread.RunJobs();
                return;
            }

            var navigation = width > 1024
                ? (Control)view.FindControl<SideBar>("DesktopNavigation")!
                : view.FindControl<BottomNavigation>("NavigationBar")!;
            ClickTaggedButton(navigation, destination);
            Dispatcher.UIThread.RunJobs();
        }

        static void ClickTaggedButton(Control root, string tag)
        {
            if (!Enum.TryParse<NativeRoute>(tag, out var route))
                throw new InvalidOperationException($"'{tag}' is not a route fixture key.");

            var button = root.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(item => (item.Tag as NativeRoute?) == route && item.IsVisible)
                ?? throw new InvalidOperationException($"No visible navigation button was found for '{tag}'.");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        internal static void Click(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            if (button.Command?.CanExecute(button.CommandParameter) == true)
                button.Command.Execute(button.CommandParameter);
        }

        internal static void Capture(Window window, string directory, string name)
        {
            FinishTransitions(window);

            if (window.Content is MainView mainView && mainView.DataContext is MusifyViewModel failed && failed.Shell.HasError)
                throw new InvalidOperationException(name + ": " + failed.Shell.ErrorMessage);

            Render(window, directory, name);
        }

        internal static void CaptureError(Window window, string directory, string name)
        {
            FinishTransitions(window);
            Render(window, directory, name);
        }

        static void FinishTransitions(Window window)
        {
            window.FocusManager?.Focus(null, NavigationMethod.Unspecified, KeyModifiers.None);
            var transitionStarted = Environment.TickCount64;
            while (Environment.TickCount64 - transitionStarted < 240)
            {
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Thread.Sleep(8);
            }
        }

        static void Render(Window window, string directory, string name)
        {
            for (var frameIndex = 0; frameIndex < 3; frameIndex++)
            {
                foreach (var visual in window.GetVisualDescendants())
                    visual.InvalidateVisual();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }

            using var frame = new Avalonia.Media.Imaging.RenderTargetBitmap(
                new PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height),
                new Vector(96, 96));
            frame.Render(window);
            frame.Save(Path.Combine(directory, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);

            var layout = window.GetVisualDescendants()
                .OfType<Control>()
                .Where(control => control.IsEffectivelyVisible)
                .Select(control => new
                {
                    type = control.GetType().Name,
                    control.Name,
                    path = string.Join(
                        "/",
                        control.GetVisualAncestors()
                            .OfType<Control>()
                            .Select(parent => parent.Name ?? parent.GetType().Name)
                            .Reverse()),
                    position = control.TranslatePoint(default, window)?.ToString(),
                    bounds = control.Bounds.Size.ToString(),
                    text = (control as TextBlock)?.Text,
                    fontSize = (control as TextBlock)?.FontSize,
                    weight = (control as TextBlock)?.FontWeight.ToString(),
                    color = (control as TextBlock)?.Foreground?.ToString()
                });

            File.WriteAllText(
                Path.Combine(directory, name + ".json"),
                System.Text.Json.JsonSerializer.Serialize(
                    layout,
                    new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine("Rendered: " + name);
        }

        internal static void Close(Window window, MainView view)
        {
            window.Close();
            view.DisposeAsync().CompleteSynchronously();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
