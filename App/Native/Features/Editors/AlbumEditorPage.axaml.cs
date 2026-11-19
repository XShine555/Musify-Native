using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Native.Core.Features.Library;
using Native.Core.Services.Ui;
using Native.Core.Shared;
using Native.Core.ViewModels;

namespace Native.Features.Editors
{
    public partial class AlbumEditorPage : UserControl
    {
        Bitmap? _preview;

        CancellationTokenSource? _filePickerCancellation;

        public IFilePickerService? FilePickerService { get; set; }

        public AlbumEditorPage()
        {
            InitializeComponent();
            SongHeading.SizeChanged += (_, _) => UpdateSongHeading();

            DetachedFromVisualTree += (_, _) =>
            {
                _filePickerCancellation?.Cancel();
                DesktopCoverPreview.Source = MobileCoverPreview.Source = null;
                _preview?.Dispose();
                _preview = null;
            };
        }

        // Mirrors the web's wrapping flex row: the 190 px search sits to the right of the title when both fit,
        // and drops under it (left-aligned) when the panel is narrow.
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
            var track = (sender as Button)?.Tag as TrackViewModel;
            var viewModel = DataContext as LibraryViewModel;
            if (track != null && viewModel != null)
                viewModel.Editor.Album.AddSong(track);
        }

        void OnRemoveSongClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var track = (sender as Button)?.Tag as TrackViewModel;
            var viewModel = DataContext as LibraryViewModel;
            if (track != null && viewModel != null)
                viewModel.Editor.Album.RemoveSong(track);
        }

        void OnChooseCoverClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnChooseCoverClicked), ChooseCoverAsync);
        }

        async Task ChooseCoverAsync()
        {
            var filePicker = FilePickerService;
            if (filePicker == null)
                return;

            var viewModel = DataContext as LibraryViewModel;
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
                    await using var stream = await selectedAsset.OpenRead();
                    var preview = new Bitmap(stream);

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
                viewModel.Editor.Album.ShowValidation($"Unable to open the selected cover image: {exception.Message}");
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }
    }
}
