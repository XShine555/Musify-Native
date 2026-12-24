using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Musify.Native.Core.Pages.Player;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Shared.Components.PlayBack;
using Musify.Native.Shell;
using Musify.Native.VisualTests.Support;

namespace Musify.Native.VisualTests.Pages.Player
{
    static class DevicePickerChecks
    {
        public static void Run(string directory)
        {
            var devices = new DevicePreviewQueue();
            using var fixture = new VisualFixture(VisualState.Filled, devices);
            var view = new MainView(fixture.Composition);
            var window = VisualHarness.Show(view, 1360);
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Pump(window);

            var player = view.FindControl<PlayerBar>("PlayerBar")!;
            var button = player.FindControl<Button>("DeviceButton")!;
            var flyout = (Flyout)button.Flyout!;
            flyout.ShowAt(button);
            VisualHarness.Pump(window);

            var entries = ((Control)flyout.Content!).GetVisualDescendants().OfType<Button>().ToArray();
            var studio = entries.Single(entry =>
                entry.DataContext is PlayBackDeviceViewModel device && device.Name == "Studio PC");
            Check(entries.Any(entry => entry.DataContext is PlayBackDeviceViewModel device
                && device.Name == "Pixel 8" && device.Icon == IconKind.DevicePhone), "The device picker shows the phone");
            Check(fixture.ViewModel.Player.ActiveDeviceName == "This device", "The current device is selected");
            studio.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            VisualHarness.WaitUntilIdle(fixture.ViewModel);
            VisualHarness.Pump(window);

            Check(fixture.ViewModel.Player.ActiveDeviceName == "Studio PC" && !devices.OwnsPlayBack,
                "The fixture transfers playback locally to Studio PC");
            Check(player.FindControl<TextBlock>("RemoteDeviceText")!.IsEffectivelyVisible,
                "The player shows the remote device label");
            VisualHarness.Capture(window, directory, "native-playing-on-device");
            window.Close();
            view.Dispose();
            Console.WriteLine("PASS: Device preview switches between the sample devices without a live service.");
        }

        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
