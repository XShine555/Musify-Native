using Avalonia.Controls;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services.Artwork;

namespace Musify.Native.Pages.Admin.Fields
{
    // Lets the administrator pick the image of an editor dialog's cover field and shows it there.
    public sealed class AdminCoverController
    {
        readonly AdminCoverField _field;

        readonly IFilePickerService _filePicker;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        readonly ImagePickerPurpose _purpose;

        CancellationTokenSource? _pickerCancellation;

        AdminCoverController(
            AdminCoverField field,
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors,
            ImagePickerPurpose purpose)
        {
            _field = field;
            _filePicker = filePicker;
            _background = background;
            _errors = errors;
            _purpose = purpose;
        }

        // The controller lives as long as the field it serves, which owns the handlers that keep it alive.
        public static void Attach(
            AdminCoverField field,
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors,
            ImagePickerPurpose purpose)
        {
            var controller = new AdminCoverController(field, filePicker, background, errors, purpose);
            field.ChooseRequested += controller.OnChooseRequested;
            field.DetachedFromVisualTree += (_, _) => controller._pickerCancellation?.Cancel();
        }

        void OnChooseRequested() => _background.Run(ChooseCoverAsync, "Choose administration cover");

        async Task ChooseCoverAsync(CancellationToken cancellationToken)
        {
            _pickerCancellation?.Cancel();
            using var pickerCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _pickerCancellation = pickerCancellation;
            try
            {
                var selectedAsset = await _filePicker.PickImageAsync(_purpose, pickerCancellation.Token);
                if (selectedAsset == null || pickerCancellation.IsCancellationRequested)
                    return;

                var preview = await CoverPreviewLoader.LoadAsync(selectedAsset, pickerCancellation.Token);
                if (pickerCancellation.IsCancellationRequested || TopLevel.GetTopLevel(_field) == null)
                {
                    preview.Dispose();
                    return;
                }

                _field.ShowPreview(preview);
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
                // The editor was closed while the picker was open.
            }
            catch (Exception exception)
            {
                _errors.Record(exception, "Open administration cover image");
                _field.ShowError(
                    UiTextFormatter.Format(UiText.UnableToOpenCoverImageFormat, UserFacingError.Describe(exception)));
            }
            finally
            {
                if (ReferenceEquals(_pickerCancellation, pickerCancellation))
                    _pickerCancellation = null;
            }
        }
    }
}
