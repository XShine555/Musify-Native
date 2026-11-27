using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services;
using Musify.Native.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Pages.Editors
{
    public partial class TrackEditorPage : View<LibraryViewModel>, IDisposable
    {
        Bitmap? _preview;

        CancellationTokenSource? _filePickerCancellation;

        public IFilePickerService? FilePickerService { get; set; }

        public TrackEditorPage()
        {
            InitializeComponent();
            DataContextChanged += (_, _) => InitializeFields();

            AttachedToVisualTree += (_, _) =>
            {
                BackgroundTasks.Run(LoadGenreOptionsAsync, "Load track editor genres");
                ViewModel?.Editor.Track.CoAuthors.LoadCommand.Execute(null);
            };
            DetachedFromVisualTree += (_, _) =>
            {
                _filePickerCancellation?.Cancel();
                ViewModel?.Editor.Track.CoAuthors.LoadCommand.Cancel();
                ViewModel?.Editor.Track.CoAuthors.SearchCommand.Cancel();
            };
        }

        async Task LoadGenreOptionsAsync(CancellationToken cancellationToken)
        {
            var library = ViewModel;
            if (library == null)
                return;

            await library.LoadAvailableGenresAsync(cancellationToken);
            SongGenres.SetOptions(library.AvailableGenres);
        }

        public void Dispose()
        {
            _filePickerCancellation?.Cancel();

            CoverPreview.Source = null;
            _preview?.Dispose();
            _preview = null;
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
                    ImagePickerPurpose.TrackCover,
                    pickerCancellation.Token);
                if (selectedAsset != null && !pickerCancellation.IsCancellationRequested)
                {
                    var preview = await CoverPreviewLoader.LoadAsync(selectedAsset, pickerCancellation.Token);

                    if (pickerCancellation.IsCancellationRequested || TopLevel.GetTopLevel(this) == null)
                    {
                        preview.Dispose();
                        return;
                    }

                    viewModel.Editor.Track.SetCover(selectedAsset);
                    CoverPreview.Source = preview;
                    _preview?.Dispose();
                    _preview = preview;
                }
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                viewModel.Editor.Track.ShowValidation(UiText.UnableToOpenSelectedCoverImagePrefix + exception.Message);
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }

        void InitializeFields()
        {
            var viewModel = ViewModel;
            if (viewModel == null || viewModel.Editor.SelectedTrack == null)
                return;

            var editor = viewModel.Editor.Track;
            SongGenres.SetSelected(editor.Tags);

            CoverPreview.Source = null;
            _preview?.Dispose();
            _preview = null;
        }

        void OnGenresChanged(object? sender, EventArgs eventArgs)
        {
            if (sender is GenrePicker picker && ViewModel != null)
                ViewModel.Editor.Track.Tags = picker.SelectedGenres;
        }

    }
}
