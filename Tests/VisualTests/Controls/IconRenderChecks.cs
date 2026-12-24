using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Musify.Native;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Shared.Components.Icons;
using Musify.Native.Shared.Components.PlayBack;

namespace Musify.Native.VisualTests.Controls
{
    static class IconRenderChecks
    {
        public static void Run(string directory, string nativeRoot)
        {
            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;

            using var document = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(nativeRoot, "App", "Assets", "Icons", "Icons.json")));
            var entries = document.RootElement
                .EnumerateObject()
                .Select(item => new IconEntry(item.Name, Enum.Parse<IconKind>(item.Name), 1, 1))
                .OrderBy(item => item.Name)
                .ToList();
            var packaged = entries.Select(entry => entry.Kind).Append(IconKind.Unknown).Append(IconKind.Brand);
            if (!Enum.GetValues<IconKind>().Order().SequenceEqual(packaged.Order()))
                throw new InvalidOperationException("Every icon kind needs exactly one packaged drawing.");

            entries.AddRange(new[]
            {
                new IconEntry("OpticalPlay", IconKind.Play, 16.0 / 11, 10.0 / 7),
                new IconEntry("OpticalSkip", IconKind.Next, 23.0 / 13, 1.775),
                new IconEntry("OpticalHeart", IconKind.Heart, 1.1, 1.1)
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

        static void VerifyPlayerStates()
        {
            using var fixture = new VisualFixture(VisualState.Filled);
            var root = new MainView(fixture.Composition);
            var window = new Window { Width = 1360, Height = 844, Content = root };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            fixture.ViewModel.Catalog.MyTracks
                .First(track => track.Title == "Raging Wolf")
                .PlayCommand
                .ExecuteAsync(null)
                .CompleteSynchronously();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var player = root.FindControl<PlayerBar>("PlayerBar")!;

            fixture.ViewModel.Player.Volume = 0.25;
            if (player.FindControl<MusifyIcon>("VolumeIcon")!.Kind != IconKind.VolumeDown)
                throw new InvalidOperationException("Low volume is missing its web icon.");

            fixture.ViewModel.Player.Volume = 0;
            if (player.FindControl<MusifyIcon>("VolumeIcon")!.Kind != IconKind.VolumeOff)
                throw new InvalidOperationException("Muted volume is missing its web icon.");

            fixture.ViewModel.Player.CurrentTrack!.IsLiked = true;
            var like = player.GetVisualDescendants().OfType<LikeIcon>().Single();
            if (like.GetVisualDescendants().OfType<MusifyIcon>().Single().Kind != IconKind.LikeFilled)
                throw new InvalidOperationException("Liking the current track does not select the filled heart.");

            fixture.ViewModel.Player.ToggleShuffleCommand.ExecuteAsync(null).CompleteSynchronously();
            fixture.ViewModel.Player.ToggleRepeatCommand.ExecuteAsync(null).CompleteSynchronously();
            if (player.FindControl<MusifyIcon>("ShuffleActionIcon")!.Tone != IconTone.Accent
                || player.FindControl<MusifyIcon>("RepeatActionIcon")!.Tone != IconTone.Accent)
                throw new InvalidOperationException("Active transport icons do not use the accent color.");

            window.Close();
            root.Dispose();
            Console.WriteLine("PASS: Player icons follow volume, favorites, shuffle and repeat states.");
        }

        sealed record IconEntry(string Name, IconKind Kind, double ScaleX, double ScaleY);
    }
}
