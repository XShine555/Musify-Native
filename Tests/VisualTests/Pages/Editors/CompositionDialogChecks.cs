using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Services.Navigation;
using Musify.Native.Pages.Albums;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.Shared.Components.PlayBack;

namespace Musify.Native.VisualTests.Pages.Editors
{
    static class CompositionDialogChecks
    {
        public static void Run()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 390, Height = 700, Content = view };
            window.Show();
            VisualHarness.Pump(window);

            var host = view.FindControl<ContentControl>("DialogHost")!;
            host.Content = new Border();
            Check(!view.DialogService.ConfirmAsync(
                    "Occupied",
                    cancellationToken: CancellationToken.None).CompleteSynchronously(),
                "An occupied modal prevents a second global confirmation");
            host.Content = null;

            var cancelled = view.DialogService.ConfirmAsync(
                "Cancel this action",
                cancellationToken: CancellationToken.None);
            VisualHarness.Pump(window);
            var panel = (ConfirmationPanel)host.Content!;
            Click(panel, UiText.Cancel);
            Check(!cancelled.CompleteSynchronously(), "Cancel resolves the confirmation as false");
            var workspace = view.FindControl<Border>("Workspace")!;
            Check(host.Content == null && workspace.Effect == null && workspace.IsHitTestVisible,
                "Closing a confirmation clears its host, blur and input block");

            var confirmed = view.DialogService.ConfirmAsync(
                "Confirm this action",
                cancellationToken: CancellationToken.None);
            VisualHarness.Pump(window);
            panel = (ConfirmationPanel)host.Content!;
            Click(panel, UiText.Delete);
            Check(confirmed.CompleteSynchronously(), "Confirm resolves the dialog as true");

            using var cancellation = new CancellationTokenSource();
            var cancelledByToken = view.DialogService.ConfirmAsync("Cancel by token", cancellation.Token);
            cancellation.Cancel();
            VisualHarness.Pump(window);
            Check(!cancelledByToken.CompleteSynchronously(), "Cancellation resolves an active confirmation as false");

            fixture.Composition.NavigationService.Navigate(NativeRoute.Albums, recordHistory: true);
            fixture.Composition.NavigationService.Navigate(NativeRoute.Queue, recordHistory: true);
            VisualHarness.Pump(window);
            var fullscreenQueue = view.FindControl<QueuePanel>("FullscreenQueue")!;
            var back = fullscreenQueue.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == UiText.BackToPreviousPage);
            back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            VisualHarness.Pump(window);
            Check(fixture.Composition.NavigationService.CurrentRoute == NativeRoute.Albums &&
                  view.FindControl<ContentControl>("PageHost")!.Content is AlbumsPage && !fullscreenQueue.IsHitTestVisible,
                "Closing the compact queue restores the previous typed route");

            var disposedRequest = view.DialogService.ConfirmAsync(
                "Close while pending",
                cancellationToken: CancellationToken.None);
            view.DisposeAsync().CompleteSynchronously();
            Check(!disposedRequest.CompleteSynchronously(),
                "Disposing the view resolves a pending confirmation as false");
            fixture.Dispose();
            Check(fixture.PlayBackDisposeCount == 1 && fixture.HttpHandlerDisposeCount == 1,
                "Composition and fixture cleanup dispose playback and HTTP resources once");

            window.Close();
            Dispatcher.UIThread.RunJobs();
            Console.WriteLine(
                "PASS: Dialog cancellation, modal occupancy, background restoration and idempotent composition ownership.");
        }

        static void Click(Control root, string label)
        {
            var button = root.GetVisualDescendants().OfType<Button>()
                .Single(control => string.Equals(control.Content as string, label, StringComparison.Ordinal));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
