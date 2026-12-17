using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Api;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared.Components.Icons;

namespace Musify.Native.Shared.Components.Artwork
{
    public sealed class ArtworkImage : Control
    {
        public static readonly StyledProperty<CoverSource?> CoverProperty =
            AvaloniaProperty.Register<ArtworkImage, CoverSource?>(nameof(Cover));

        public static readonly AttachedProperty<ArtworkLoader?> LoaderProperty =
            AvaloniaProperty.RegisterAttached<ArtworkImage, Control, ArtworkLoader?>("Loader", inherits: true);

        public static readonly StyledProperty<string> CoverKindProperty =
            AvaloniaProperty.Register<ArtworkImage, string>(nameof(CoverKind), "Song");

        public static readonly StyledProperty<IBrush?> PlaceholderForegroundProperty =
            AvaloniaProperty.Register<ArtworkImage, IBrush?>(nameof(PlaceholderForeground), Brushes.White);

        public static readonly StyledProperty<bool> ShowsPlaceholderProperty =
            AvaloniaProperty.Register<ArtworkImage, bool>(nameof(ShowsPlaceholder), true);

        CancellationTokenSource? _request;

        CoverSource? _requestedCover;

        int _requestedWidthPixels;

        bool _isAttached;

        ArtworkLease? _lease;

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

        public CoverSource? Cover
        {
            get => GetValue(CoverProperty);
            set => SetValue(CoverProperty, value);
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

        // Off where the surface behind the artwork already says that there is no picture.
        public bool ShowsPlaceholder
        {
            get => GetValue(ShowsPlaceholderProperty);
            set => SetValue(ShowsPlaceholderProperty, value);
        }

        public static ArtworkLoader? GetLoader(Control control) => control.GetValue(LoaderProperty);

        public static void SetLoader(Control control, ArtworkLoader? loader) => control.SetValue(LoaderProperty, loader);

        static ArtworkImage() => AffectsRender<ArtworkImage>(
            CoverKindProperty,
            PlaceholderForegroundProperty,
            ShowsPlaceholderProperty);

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

            if (!ShowsPlaceholder)
                return;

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

            if (change.Property == CoverProperty || change.Property == LoaderProperty || change.Property == BoundsProperty)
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

            var cover = Cover;
            var widthPixels = GetNeededWidthPixels();
            var isSameCover = cover == _requestedCover;
            if (_request != null && isSameCover && widthPixels <= _requestedWidthPixels)
                return;

            // A larger size for the same cover keeps the shown image until the sharper one arrives.
            if (isSameCover)
                CancelRequest();
            else
                ReleaseArtwork();

            _requestedCover = cover;
            _requestedWidthPixels = widthPixels;

            var loader = GetValue(LoaderProperty);
            if (loader == null || cover == null || widthPixels == 0)
                return;

            var size = CoverSource.SizeForPixels(widthPixels);
            var key = new ArtworkKey(cover.Select(size), Math.Min(widthPixels, CoverSource.NativePixels(size)));
            var request = new CancellationTokenSource();
            _request = request;
            loader.Load(key, lease => ShowArtwork(request, lease), request.Token);
        }

        int GetNeededWidthPixels()
        {
            var length = Math.Max(Bounds.Width, Bounds.Height);
            if (length <= 0 && !double.IsNaN(Width) && !double.IsNaN(Height))
                length = Math.Max(Width, Height);

            if (length <= 0)
                return 0;

            var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;

            return CoverSource.BucketPixels(length * scaling);
        }

        void ShowArtwork(CancellationTokenSource request, ArtworkLease lease)
        {
            if (!ReferenceEquals(request, _request))
            {
                lease.Dispose();
                return;
            }

            var previous = _lease;
            _lease = lease;
            Source = lease.Bitmap;
            previous?.Dispose();
        }

        void CancelRequest()
        {
            var request = _request;
            _request = null;
            if (request == null)
                return;

            request.Cancel();
            request.Dispose();
        }

        void ReleaseArtwork()
        {
            CancelRequest();
            _requestedCover = null;
            _requestedWidthPixels = 0;

            Source = null;
            _lease?.Dispose();
            _lease = null;
        }
    }
}
