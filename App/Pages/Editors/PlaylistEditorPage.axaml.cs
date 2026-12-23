using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Pages.Editors
{
    public partial class PlaylistEditorPage : View<LibraryViewModel>
    {
        readonly IFilePickerService _filePicker;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        Bitmap? _preview;

        CancellationTokenSource? _filePickerCancellation;

        public PlaylistEditorPage(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            _filePicker = filePicker;
            _background = background;
            _errors = errors;
            InitializeComponent();

            AttachedToVisualTree += (_, _) =>
            {
                FocusInitialElement();
                ViewModel?.Editor.Playlist.CoAuthors.LoadCommand.Execute(null);
            };

            DetachedFromVisualTree += (_, _) =>
            {
                _filePickerCancellation?.Cancel();
                ViewModel?.Editor.Playlist.CoAuthors.LoadCommand.Cancel();
                ViewModel?.Editor.Playlist.CoAuthors.SearchCommand.Cancel();
                SelectedCoverPreview.Source = null;
                _preview?.Dispose();
                _preview = null;
            };

            KeyDown += (_, eventArgs) =>
            {
                if (eventArgs.Key == Key.Escape && ViewModel != null && ViewModel.IsLoading == false)
                {
                    ViewModel.Editor.CancelEditorCommand.Execute(null);
                    eventArgs.Handled = true;
                }
            };
        }

        void FocusInitialElement()
        {
            if (OptionSheet.IsPhoneWidth(this))
                DialogSurface.Focus();
            else
                NameInput.Focus();
        }

        void OnChooseCoverClicked(object? sender, RoutedEventArgs eventArgs)
        {
            _background.Run(_ => ChooseCoverAsync(), nameof(OnChooseCoverClicked));
        }

        async Task ChooseCoverAsync()
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            _filePickerCancellation?.Cancel();
            using var pickerCancellation = new CancellationTokenSource();
            _filePickerCancellation = pickerCancellation;
            try
            {
                var selectedAsset = await _filePicker.PickImageAsync(
                    ImagePickerPurpose.PlaylistCover,
                    pickerCancellation.Token);
                if (selectedAsset != null
                    && !pickerCancellation.IsCancellationRequested
                    && TopLevel.GetTopLevel(this) != null)
                {
                    var preview = await CoverPreviewLoader.LoadAsync(selectedAsset, pickerCancellation.Token);

                    if (pickerCancellation.IsCancellationRequested || TopLevel.GetTopLevel(this) == null)
                    {
                        preview.Dispose();
                        return;
                    }

                    viewModel.Editor.Playlist.SetCover(selectedAsset);
                    SelectedCoverPreview.Source = preview;
                    _preview?.Dispose();
                    _preview = preview;
                }
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _errors.Record(exception, "Open playlist cover image");
                viewModel.Editor.Playlist.ShowValidation(
                    UiTextFormatter.Format(UiText.UnableToOpenCoverImageFormat, UserFacingError.Describe(exception)));
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }
    }
}
