using System.Net.Http;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Native.Shared.Components
{
    /// <summary>Loads catalog artwork without blocking layout or retaining unbounded image caches.</summary>
    public sealed class ArtworkImage : Control
    {
        const int MaximumArtworkBytes = 8 * 1024 * 1024;

        static readonly HttpClient _client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };

        public static readonly StyledProperty<string?> AddressProperty =
            AvaloniaProperty.Register<ArtworkImage, string?>(nameof(Address));

        public static readonly StyledProperty<string> CoverKindProperty =
            AvaloniaProperty.Register<ArtworkImage, string>(nameof(CoverKind), "Song");

        public static readonly StyledProperty<IBrush?> PlaceholderForegroundProperty =
            AvaloniaProperty.Register<ArtworkImage, IBrush?>(nameof(PlaceholderForeground), Brushes.White);

        CancellationTokenSource? _request;

        Bitmap? _bitmap;

        Bitmap? _source;

        Bitmap? Source
        {
            get => _source;
            set
            {
                _source = value;
                InvalidateVisual();
            }
        }

        public string? Address
        {
            get => GetValue(AddressProperty);
            set => SetValue(AddressProperty, value);
        }

        public string CoverKind
        {
            get => GetValue(CoverKindProperty);
            set => SetValue(CoverKindProperty, value);
        }

        public IBrush? PlaceholderForeground
        {
            get => GetValue(PlaceholderForegroundProperty);
            set => SetValue(PlaceholderForegroundProperty, value);
        }

        static ArtworkImage() => AffectsRender<ArtworkImage>(CoverKindProperty, PlaceholderForegroundProperty);

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var image = Source;
            if (image != null)
            {
                var scale = Math.Max(Bounds.Width / image.Size.Width, Bounds.Height / image.Size.Height);
                if (scale <= 0)
                    return;

                var width = Bounds.Width / scale;
                var height = Bounds.Height / scale;
                context.DrawImage(
                    image,
                    new Rect((image.Size.Width - width) / 2, (image.Size.Height - height) / 2, width, height),
                    new Rect(Bounds.Size));
                return;
            }

            var size = Math.Min(
                56,
                Math.Min(Bounds.Width, Bounds.Height) * (CoverKind == "Favorite" ? 0.357142857 : 0.35));
            MusifyIcon.Draw(
                context,
                CoverKind,
                new Rect((Bounds.Width - size) / 2, (Bounds.Height - size) / 2, size, size),
                PlaceholderForeground,
                artworkScale: null);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == AddressProperty)
            {
                _ = LoadArtworkAsync(Address);
            }
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnDetachedFromVisualTree(eventArgs);

            _request?.Cancel();
            Source = null;
            _bitmap?.Dispose();
            _bitmap = null;
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnAttachedToVisualTree(eventArgs);

            _ = LoadArtworkAsync(Address);
        }

        async Task LoadArtworkAsync(string? address)
        {
            _request?.Cancel();
            _request?.Dispose();
            var request = new CancellationTokenSource();
            var cancellationToken = request.Token;
            _request = request;

            Source = null;
            _bitmap?.Dispose();
            _bitmap = null;

            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
                || (uri.Scheme != "http" && uri.Scheme != "https")
                || uri.UserInfo.Length > 0)
            {
                return;
            }

            try
            {
                using var response = await _client.GetAsync(
                    uri,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > MaximumArtworkBytes)
                    return;

                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var buffer = new MemoryStream();
                var bytes = new byte[16384];

                int read;
                while ((read = await stream.ReadAsync(bytes, cancellationToken)) > 0)
                {
                    if (buffer.Length + read > MaximumArtworkBytes)
                        return;
                    await buffer.WriteAsync(bytes.AsMemory(0, read), cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();
                buffer.Position = 0;
                var bitmap = Bitmap.DecodeToWidth(buffer, 512);

                if (cancellationToken.IsCancellationRequested)
                {
                    bitmap.Dispose();
                    return;
                }

                _bitmap = bitmap;
                Source = bitmap;
            }
            catch (Exception error)
                when ((error as HttpRequestException) != null
                    || (error as OperationCanceledException) != null
                    || (error as ArgumentException) != null
                    || (error as IOException) != null
                    || (error as NotSupportedException) != null)
            {
                // Covers are optional. Keep the surrounding catalog placeholder on failure.
            }
        }
    }
}
