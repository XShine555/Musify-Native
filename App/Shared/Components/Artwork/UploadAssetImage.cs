using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Models.Uploads;

namespace Musify.Native.Shared.Components.Artwork
{
    public sealed class UploadAssetImage : Image
    {
        public static readonly StyledProperty<UploadAsset?> AssetProperty =
            AvaloniaProperty.Register<UploadAssetImage, UploadAsset?>(nameof(Asset));

        CancellationTokenSource? _request;

        Bitmap? _bitmap;

        bool _isAttached;

        public UploadAssetImage()
        {
            Stretch = Stretch.UniformToFill;
        }

        public UploadAsset? Asset
        {
            get => GetValue(AssetProperty);
            set => SetValue(AssetProperty, value);
        }

        protected override Type StyleKeyOverride => typeof(Image);

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == AssetProperty)
                Reload();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnAttachedToVisualTree(eventArgs);

            _isAttached = true;
            Reload();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs eventArgs)
        {
            base.OnDetachedFromVisualTree(eventArgs);

            _isAttached = false;
            Release();
        }

        void Reload()
        {
            Release();

            var asset = Asset;
            var loader = ArtworkImage.GetLoader(this);
            if (!_isAttached || asset == null || loader == null)
                return;

            var request = new CancellationTokenSource();
            _request = request;
            loader.LoadAsset(asset, Show, request.Token);
        }

        void Show(Bitmap bitmap)
        {
            _bitmap = bitmap;
            Source = bitmap;
        }

        void Release()
        {
            _request?.Cancel();
            _request?.Dispose();
            _request = null;

            Source = null;
            _bitmap?.Dispose();
            _bitmap = null;
        }
    }
}
