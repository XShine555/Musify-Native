using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Musify.Native.Services;

namespace Musify.Native.Shared.Components
{
    public sealed class ArtworkImage : Control
    {
        public static readonly StyledProperty<string?> AddressProperty =
            AvaloniaProperty.Register<ArtworkImage, string?>(nameof(Address));

        public static readonly AttachedProperty<ArtworkLoader?> LoaderProperty =
            AvaloniaProperty.RegisterAttached<ArtworkImage, Control, ArtworkLoader?>("Loader", inherits: true);

        public static readonly StyledProperty<string> CoverKindProperty =
            AvaloniaProperty.Register<ArtworkImage, string>(nameof(CoverKind), "Song");

        public static readonly StyledProperty<IBrush?> PlaceholderForegroundProperty =
            AvaloniaProperty.Register<ArtworkImage, IBrush?>(nameof(PlaceholderForeground), Brushes.White);

        CancellationTokenSource? _request;

        string? _requestedAddress;

        bool _isAttached;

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

        public static ArtworkLoader? GetLoader(Control control) => control.GetValue(LoaderProperty);

        public static void SetLoader(Control control, ArtworkLoader? loader) => control.SetValue(LoaderProperty, loader);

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

            if (change.Property == AddressProperty || change.Property == LoaderProperty)
                StartLoad();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnAttachedToVisualTree(eventArgs);

            _isAttached = true;
            StartLoad();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnDetachedFromVisualTree(eventArgs);

            _isAttached = false;
            ReleaseArtwork();
        }

        void StartLoad()
        {
            if (!_isAttached)
                return;

            var address = Address;
            if (_request != null && _requestedAddress == address)
                return;

            ReleaseArtwork();
            _requestedAddress = address;

            var loader = GetValue(LoaderProperty);
            if (loader == null || string.IsNullOrWhiteSpace(address))
                return;

            var request = new CancellationTokenSource();
            _request = request;
            loader.Load(address, bitmap => ShowArtwork(request, bitmap), request.Token);
        }

        void ShowArtwork(CancellationTokenSource request, Bitmap bitmap)
        {
            if (!ReferenceEquals(request, _request))
            {
                bitmap.Dispose();
                return;
            }

            _bitmap = bitmap;
            Source = bitmap;
        }

        void ReleaseArtwork()
        {
            var request = _request;
            _request = null;
            _requestedAddress = null;

            if (request != null)
            {
                request.Cancel();
                request.Dispose();
            }

            Source = null;
            _bitmap?.Dispose();
            _bitmap = null;
        }
    }
}
