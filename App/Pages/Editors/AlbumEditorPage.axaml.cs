using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.ViewModels;
using Musify.Native.Services;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Editors
{
    public partial class AlbumEditorPage : View<LibraryViewModel>
    {
        Bitmap? _preview;

        CancellationTokenSource? _filePickerCancellation;

        CancellationTokenSource? _tracksRequest;

        public IFilePickerService? FilePickerService { get; set; }

        public AlbumEditorPage()
        {
            InitializeComponent();
            SongHeading.SizeChanged += (_, _) => UpdateSongHeading();
            AttachedToVisualTree += (_, _) => BackgroundTasks.Run(LoadTracksAsync, "Load album editor tracks");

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

        void UpdateSongHeading()
        {
            const double searchWidth = 190, gap = 16;
            var titleWidth = AvailableSongsTitle.DesiredSize.Width;
            var fitsOnOneLine = SongHeading.Bounds.Width >= titleWidth + gap + searchWidth;

            SongHeading.ColumnDefinitions[1].Width = fitsOnOneLine ? GridLength.Auto : new GridLength(0);
            SongHeading.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);

            if (SongHeading.RowDefinitions.Count == 0)
            {
                SongHeading.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                SongHeading.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            Grid.SetColumn(SongSearchSurface, fitsOnOneLine ? 1 : 0);
            Grid.SetRow(SongSearchSurface, fitsOnOneLine ? 0 : 1);
            SongSearchSurface.HorizontalAlignment = fitsOnOneLine
                ? Avalonia.Layout.HorizontalAlignment.Right
                : Avalonia.Layout.HorizontalAlignment.Left;
            SongSearchSurface.Margin = new Thickness(0, fitsOnOneLine ? 0 : gap, 0, 0);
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
            }
            catch (Exception exception)
            {
                viewModel.Editor.Album.ShowValidation(UiText.UnableToOpenSelectedCoverImagePrefix + exception.Message);
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }
    }
}
