using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Native;
using Native.Shared.Components;

namespace Native.VisualTests.Controls
{
    internal static class IconRenderChecks
    {
        public static void Run(string directory, string nativeRoot)
        {
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;

            using var document = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(nativeRoot, "App", "Native", "Assets", "Icons", "icons.json")));
            var entries = document.RootElement
                .EnumerateObject()
                .Select(item => new IconEntry(item.Name, item.Name, 1, 1))
                .OrderBy(item => item.Name)
                .ToList();
            entries.AddRange(new[]
            {
                new IconEntry("OpticalPlay", "Play", 16.0 / 11, 10.0 / 7),
                new IconEntry("OpticalSkip", "Next", 23.0 / 13, 1.775),
                new IconEntry("OpticalHeart", "Heart", 1.1, 1.1)
            });

            const int width = 640;
            var height = ((entries.Count + 9) / 10) * 64;
            var canvas = new Canvas { Background = Brushes.Black, Width = width, Height = height };
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                var icon = new MusifyIcon
                {
                    Kind = entry.Kind,
                    Size = 24,
                    Width = 24,
                    Height = 24,
                    Foreground = Brushes.White,
                    ArtworkScale = new Vector(entry.ScaleX, entry.ScaleY)
                };
                Canvas.SetLeft(icon, index % 10 * 64 + 20);
                Canvas.SetTop(icon, index / 10 * 64 + 20);
                canvas.Children.Add(icon);
            }

            var window = new Window { Width = width, Height = height, Content = canvas };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(window);
            bitmap.Save(Path.Combine(directory, "icons-native.png"), PngBitmapEncoderOptions.Default);
            File.WriteAllText(Path.Combine(directory, "icons-atlas.json"), JsonSerializer.Serialize(entries));
            window.Close();

            VerifyPlayerStates();
            Console.WriteLine($"Rendered {entries.Count} icon variants and fill-box transformations.");
        }

        private static void VerifyPlayerStates()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var root = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = root };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            fixture.ViewModel.Library.MyTracks
                .First(track => track.Title == "Raging Wolf")
                .PlayCommand
                .ExecuteAsync()
                .GetAwaiter()
                .GetResult();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var player = root.FindControl<PlayerBar>("PlayerBar")!;

            fixture.ViewModel.Player.Volume = 0.25;
            if (player.FindControl<MusifyIcon>("VolumeIcon")!.Kind != "VolumeDown")
                throw new InvalidOperationException("Low volume is missing its web icon.");

            fixture.ViewModel.Player.Volume = 0;
            if (player.FindControl<MusifyIcon>("VolumeIcon")!.Kind != "VolumeOff")
                throw new InvalidOperationException("Muted volume is missing its web icon.");

            fixture.ViewModel.Player.CurrentTrack!.IsLiked = true;
            var like = player.GetVisualDescendants().OfType<LikeIcon>().Single();
            if (like.GetVisualDescendants().OfType<MusifyIcon>().Single().Kind != "LikeFilled")
                throw new InvalidOperationException("Liking the current track does not select the filled heart.");

            fixture.ViewModel.Player.ToggleShuffleCommand.ExecuteAsync().GetAwaiter().GetResult();
            fixture.ViewModel.Player.ToggleRepeatCommand.ExecuteAsync().GetAwaiter().GetResult();
            if (player.FindControl<MusifyIcon>("ShuffleActionIcon")!.Tag as string != "Musify.Brush.Icon.Accent"
                || player.FindControl<MusifyIcon>("RepeatActionIcon")!.Tag as string != "Musify.Brush.Icon.Accent")
                throw new InvalidOperationException("Active transport icons do not use the accent color.");

            window.Close();
            root.DisposeAsync().AsTask().GetAwaiter().GetResult();
            Console.WriteLine("PASS: Player icons follow volume, favorites, shuffle and repeat states.");
        }

        private sealed record IconEntry(string Name, string Kind, double ScaleX, double ScaleY);
    }
}
