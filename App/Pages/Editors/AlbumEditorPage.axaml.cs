using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.ViewModels;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Editors
{
    public partial class AlbumEditorPage : View<LibraryViewModel>
    {
        readonly IFilePickerService _filePicker;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        Bitmap? _preview;

        CancellationTokenSource? _filePickerCancellation;

        CancellationTokenSource? _tracksRequest;

        public AlbumEditorPage(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            _filePicker = filePicker;
            _background = background;
            _errors = errors;
            InitializeComponent();
            AttachedToVisualTree += (_, _) => _background.Run(LoadTracksAsync, "Load album editor tracks");

            DetachedFromVisualTree += (_, _) =>
            {
                _filePickerCancellation?.Cancel();
                _tracksRequest?.Cancel();
                DesktopCoverPreview.Source = MobileCoverPreview.Source = null;
                _preview?.Dispose();
                _preview = null;
            };
        }

        async Task LoadTracksAsync(CancellationToken cancellationToken)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _tracksRequest = request;
            try
            {
                await viewModel.LoadAllOwnedTracksAsync(request.Token);
            }
            finally
            {
                if (ReferenceEquals(_tracksRequest, request))
                    _tracksRequest = null;
            }
        }

        void OnAddSongClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is TrackViewModel track && ViewModel != null)
                ViewModel.Editor.Album.AddSong(track);
        }

        void OnRemoveSongClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is TrackViewModel track && ViewModel != null)
                ViewModel.Editor.Album.RemoveSong(track);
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
                    ImagePickerPurpose.AlbumCover,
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

                    viewModel.Editor.Album.SetCover(selectedAsset);
                    DesktopCoverPreview.Source = MobileCoverPreview.Source = preview;
                    _preview?.Dispose();
                    _preview = preview;
                }
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
                // A newer picker or the detached page cancelled this one.
            }
            catch (Exception exception)
            {
                _errors.Record(exception, "Open album cover image");
                viewModel.Editor.Album.ShowValidation(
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
