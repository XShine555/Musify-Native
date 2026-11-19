using Avalonia.Media;
using Musify.Native.Shell;

namespace Musify.Native.VisualTests.Controls
{
    static class TextRasterChecks
    {
        public static void Run(string outputDirectory)
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, 1360);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);

            VisualHarness.Navigate(view, 1360, "Explore");
            VisualHarness.Capture(window, outputDirectory, "text-default");

            TextOptions.SetTextRenderingMode(window, TextRenderingMode.Antialias);
            VisualHarness.Capture(window, outputDirectory, "text-antialias");

            VisualHarness.Close(window, view);
        }
    }
}
