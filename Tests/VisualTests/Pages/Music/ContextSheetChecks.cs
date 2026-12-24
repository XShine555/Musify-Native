using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Musify.Native.Shared.Components.Dialogs;
using Musify.Native.VisualTests.Controls;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests.Pages.Music
{
    static class ContextSheetChecks
    {
        public static void Run(string directory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = new Window { Width = 390, Height = 844, Content = view };
            window.Show();
            Wait(window, () => !fixture.ViewModel.Shell.IsLoading && fixture.ViewModel.Catalog.MyTracks.Count > 0);

            PageInteractionChecks.Navigate(window, view, 390, "Music");
            var track = window.GetVisualDescendants().OfType<Button>()
                .First(button => button.IsEffectivelyVisible && button.Classes.Contains("compact-song-main"));
            track.RaiseEvent(new ContextRequestedEventArgs());
            Wait(window, () => OptionSheet.IsAnyOpen);
            Settle(window);
            Directory.CreateDirectory(directory);
            VisualHarness.Capture(window, directory, "native-context-sheet-390");
            Check(window.GetVisualDescendants().OfType<Button>().Any(button => button.Classes.Contains("sheet-option")),
                "A long press on a song opens the actions sheet on a phone");
            OptionSheet.CloseActive();
            Wait(window, () => !OptionSheet.IsAnyOpen);
            Console.WriteLine("PASS: Song actions open as a bottom sheet at 390 px.");
        }

        static void Settle(Window window)
        {
            var until = Environment.TickCount64 + 700;
            while (Environment.TickCount64 < until)
            {
                VisualHarness.Pump(window);
                Thread.Sleep(10);
            }
        }

        static void Wait(Window window, Func<bool> ready)
        {
            var started = Environment.TickCount64;
            do
            {
                VisualHarness.Pump(window);
                if (ready())
                    return;

                Thread.Sleep(10);
            }
            while (Environment.TickCount64 - started < 5000);

            throw new TimeoutException("The context sheet fixture did not become ready.");
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
