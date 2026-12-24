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

            var host = view.Dialogs;
            var cancelled = view.DialogService.ConfirmAsync(
                "Cancel this action",
                cancellationToken: CancellationToken.None);
            VisualHarness.Pump(window);
            Check(!view.DialogService.ConfirmAsync("Occupied", CancellationToken.None).CompleteSynchronously(),
                "A pending confirmation prevents a second one");
            var panel = (ConfirmationPanel)host.Top!;
            Click(panel, UiText.Cancel);
            Check(!cancelled.CompleteSynchronously(), "Cancel resolves the confirmation as false");
            var workspace = view.FindControl<Border>("Workspace")!;
            Check(!host.IsOpen && workspace.Effect == null && workspace.IsHitTestVisible,
                "Closing a confirmation clears its host, blur and input block");

            var confirmed = view.DialogService.ConfirmAsync(
                "Confirm this action",
                cancellationToken: CancellationToken.None);
            VisualHarness.Pump(window);
            panel = (ConfirmationPanel)host.Top!;
            Click(panel, UiText.Delete);
            Check(confirmed.CompleteSynchronously(), "Confirm resolves the dialog as true");

            CheckStackedDialogs(fixture, view, window);
            CheckErrorNotice(fixture, view, window);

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

        static void CheckStackedDialogs(VisualFixture fixture, MainView view, Window window)
        {
            var workspace = view.FindControl<Border>("Workspace")!;
            fixture.ViewModel.PlaylistEditor.CreateCommand.Execute(null);
            VisualHarness.Pump(window);
            var editor = view.Dialogs.Top;
            var confirmation = view.DialogService.ConfirmAsync("Over the editor", CancellationToken.None);
            VisualHarness.Pump(window);
            Check(view.Dialogs.Top is ConfirmationPanel, "A confirmation opens over an open editor");

            view.Dialogs.TryDismiss();
            VisualHarness.Pump(window);
            Check(!confirmation.CompleteSynchronously() && view.Dialogs.Top == editor && workspace.Effect != null,
                "Dismissing closes only the top dialog and keeps the background blocked");

            view.Dialogs.TryDismiss();
            VisualHarness.Pump(window);
            Check(!view.Dialogs.IsOpen && workspace.Effect == null && workspace.IsHitTestVisible,
                "Dismissing the last dialog returns to the page");
        }

        static void CheckErrorNotice(VisualFixture fixture, MainView view, Window window)
        {
            var notice = view.FindControl<Border>("ErrorNotice")!;
            Check(!notice.IsVisible, "The error notice is hidden without an error");

            fixture.ViewModel.Shell.ReportMessage(UiText.PlayBackActiveOnAnotherDevice);
            VisualHarness.Pump(window);
            Check(notice.IsEffectivelyVisible && notice.Bounds.Width <= window.Width - 32,
                "A reported error is shown inside the window");

            notice.GetVisualDescendants().OfType<Button>().Single().Command!.Execute(null);
            VisualHarness.Pump(window);
            Check(!notice.IsVisible && !fixture.ViewModel.Shell.HasError, "Dismissing the notice clears the error");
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
