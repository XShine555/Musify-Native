using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Automation;
using Native;
using Native.Core.Services.Navigation;
using Native.Shared.Components;
using Native.Features.Explore;

namespace Native.VisualTests.Features.Editors
{
    internal static class CompositionDialogChecks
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
            Check(!fixture.Composition.DialogService.ConfirmAsync(
                    "Occupied",
                    cancellationToken: CancellationToken.None).GetAwaiter().GetResult(),
                "An occupied modal prevents a second global confirmation");
            host.Content = null;

            var cancelled = fixture.Composition.DialogService.ConfirmAsync(
                "Cancel this action",
                cancellationToken: CancellationToken.None);
            VisualHarness.Pump(window);
            var panel = (ConfirmationPanel)host.Content!;
            Click(panel, "Cancel");
            Check(!cancelled.GetAwaiter().GetResult(), "Cancel resolves the confirmation as false");
            var workspace = view.FindControl<Border>("Workspace")!;
            Check(host.Content == null && workspace.Effect == null && workspace.IsHitTestVisible,
                "Closing a confirmation clears its host, blur and input block");

            var confirmed = fixture.Composition.DialogService.ConfirmAsync(
                "Confirm this action",
                cancellationToken: CancellationToken.None);
            VisualHarness.Pump(window);
            panel = (ConfirmationPanel)host.Content!;
            Click(panel, "Delete");
            Check(confirmed.GetAwaiter().GetResult(), "Confirm resolves the dialog as true");

            using var cancellation = new CancellationTokenSource();
            var cancelledByToken = fixture.Composition.DialogService.ConfirmAsync("Cancel by token", cancellation.Token);
            cancellation.Cancel();
            VisualHarness.Pump(window);
            Check(!cancelledByToken.GetAwaiter().GetResult(), "Cancellation resolves an active confirmation as false");

            fixture.Composition.NavigationService.Navigate(NativeRoute.Explore, recordHistory: true);
            fixture.Composition.NavigationService.Navigate(NativeRoute.Queue, recordHistory: true);
            VisualHarness.Pump(window);
            var fullscreenQueue = view.FindControl<QueuePanel>("FullscreenQueue")!;
            var back = fullscreenQueue.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Back to previous page");
            back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            VisualHarness.Pump(window);
            Check(fixture.Composition.NavigationService.CurrentRoute == NativeRoute.Explore &&
                  view.FindControl<ContentControl>("PageHost")!.Content is ExplorePage && !fullscreenQueue.IsVisible,
                "Closing the compact queue restores the previous typed route");

            var disposedRequest = fixture.Composition.DialogService.ConfirmAsync(
                "Close while pending",
                cancellationToken: CancellationToken.None);
            fixture.Composition.DisposeAsync().AsTask().GetAwaiter().GetResult();
            Check(!disposedRequest.GetAwaiter().GetResult(),
                "Disposing composition resolves a pending confirmation as false");
            view.DisposeAsync().AsTask().GetAwaiter().GetResult();
            fixture.Dispose();
            Check(fixture.PlaybackDisposeCount == 1 && fixture.HttpHandlerDisposeCount == 1,
                "Composition and fixture cleanup dispose playback and HTTP resources once");

            window.Close();
            Dispatcher.UIThread.RunJobs();
            Console.WriteLine(
                "PASS: Dialog cancellation, modal occupancy, background restoration and idempotent composition ownership.");
        }

        private static void Click(Control root, string label)
        {
            var button = root.GetVisualDescendants().OfType<Button>()
                .Single(control => string.Equals(control.Content as string, label, StringComparison.Ordinal));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
