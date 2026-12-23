using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Uploads;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Services.Artwork
{
    public sealed class CoverPicker
    {
        const string ChooseOperation = "Choose a cover image";

        const int PreviewDecodeWidthPixels = 512;

        readonly Visual _owner;

        readonly ICoverPickerTarget _target;

        readonly IFilePickerService _filePicker;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        readonly ImagePickerPurpose _purpose;

        CancellationTokenSource? _request;

        Bitmap? _preview;

        CoverPicker(
            Visual owner,
            ICoverPickerTarget target,
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors,
            ImagePickerPurpose purpose)
        {
            _owner = owner;
            _target = target;
            _filePicker = filePicker;
            _background = background;
            _errors = errors;
            _purpose = purpose;
        }

        public static CoverPicker Create<TOwner>(
            TOwner owner,
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors,
            ImagePickerPurpose purpose)
            where TOwner : Visual, ICoverPickerTarget =>
            new CoverPicker(owner, owner, filePicker, background, errors, purpose);

        public void Choose() => _background.Run(ChooseAsync, ChooseOperation);

        public void Cancel()
        {
            var request = _request;
            _request = null;
            request?.Cancel();
        }

        public void Clear()
        {
            Cancel();
            _target.ClearCover();
            ReplacePreview(null);
        }

        public Bitmap? TakePreview()
        {
            var preview = _preview;
            _preview = null;

            return preview;
        }

        async Task ChooseAsync(CancellationToken cancellationToken)
        {
            Cancel();
            using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _request = request;

            try
            {
                var asset = await _filePicker.PickImageAsync(_purpose, request.Token);
                if (asset != null && IsActive(request))
                    await ShowAsync(asset, request);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _errors.Record(exception, ChooseOperation);
                if (IsActive(request))
                    _target.ShowCoverError(
                        UiTextFormatter.Format(UiText.UnableToOpenCoverImageFormat, UserFacingError.Describe(exception)));
            }
            finally
            {
                if (ReferenceEquals(_request, request))
                    _request = null;
            }
        }

        async Task ShowAsync(UploadAsset asset, CancellationTokenSource request)
        {
            var preview = await Task.Run(() => DecodeAsync(asset), request.Token);
            if (!IsActive(request))
            {
                preview.Dispose();
                return;
            }

            _target.ShowCover(new PickedCover(asset, preview));
            ReplacePreview(preview);
        }

        bool IsActive(CancellationTokenSource request) =>
            !request.IsCancellationRequested && TopLevel.GetTopLevel(_owner) != null;

        void ReplacePreview(Bitmap? preview)
        {
            _preview?.Dispose();
            _preview = preview;
        }

        static async Task<Bitmap> DecodeAsync(UploadAsset asset)
        {
            await using var stream = await asset.OpenRead();

            return Bitmap.DecodeToWidth(stream, PreviewDecodeWidthPixels);
        }
    }
}
