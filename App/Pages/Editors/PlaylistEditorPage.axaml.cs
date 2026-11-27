using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Editors
{
    public partial class PlaylistEditorPage : View<LibraryViewModel>
    {
        Bitmap? _preview;

        CancellationTokenSource? _filePickerCancellation;

        public IFilePickerService? FilePickerService { get; set; }

        public PlaylistEditorPage()
        {
            InitializeComponent();

            AttachedToVisualTree += (_, _) =>
            {
                NameInput.Focus();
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

        void OnChooseCoverClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
        {
            BackgroundTasks.Run(_ => ChooseCoverAsync(), nameof(OnChooseCoverClicked));
        }

        async Task ChooseCoverAsync()
        {
            var filePicker = FilePickerService;
            if (filePicker == null)
                return;

            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            _filePickerCancellation?.Cancel();
            using var pickerCancellation = new CancellationTokenSource();
            _filePickerCancellation = pickerCancellation;
            try
            {
                var selectedAsset = await filePicker.PickImageAsync(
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
                viewModel.Editor.Playlist.ShowValidation(UiText.UnableToOpenSelectedCoverImagePrefix + exception.Message);
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }
    }
}
