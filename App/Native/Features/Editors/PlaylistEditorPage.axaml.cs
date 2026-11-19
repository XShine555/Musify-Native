using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Native.Core.Features.Library;
using Native.Core.Services.Ui;
using Native.Core.Shared;

namespace Native.Features.Editors
{
    public partial class PlaylistEditorPage : UserControl
    {
        Bitmap? _preview;

        CancellationTokenSource? _filePickerCancellation;

        public IFilePickerService? FilePickerService { get; set; }

        public PlaylistEditorPage()
        {
            InitializeComponent();
            SizeChanged += (_, _) => UpdateResponsiveLayout();

            AttachedToVisualTree += (_, _) =>
            {
                UpdateResponsiveLayout();
                NameInput.Focus();
            };

            DetachedFromVisualTree += (_, _) =>
            {
                _filePickerCancellation?.Cancel();
                SelectedCoverPreview.Source = null;
                _preview?.Dispose();
                _preview = null;
            };

            KeyDown += (_, eventArgs) =>
            {
                var viewModel = DataContext as LibraryViewModel;
                if (eventArgs.Key == Key.Escape && viewModel != null && viewModel.IsLoading == false)
                {
                    viewModel.Editor.CancelEditorCommand.Execute(null);
                    eventArgs.Handled = true;
                }
            };
        }

        void UpdateResponsiveLayout()
        {
            if (Bounds.Width <= 0 || Bounds.Height <= 0)
                return;

            // The WebApp switches this editor to its stacked, scrollable layout on
            // tablet widths and short desktop windows as well as on phones.
            var compact = Bounds.Width <= 1024 || Bounds.Height <= 568;

            DialogSurface.Width = Math.Min(compact ? 480 : 840, Math.Max(0, Bounds.Width - (compact ? 32 : 48)));
            DialogSurface.Height = Math.Min(compact ? 720 : 520, Math.Max(0, Bounds.Height - (compact ? 32 : 48)));
            DialogSurface.Padding = compact ? new Thickness(24) : new Thickness(32, 24);
            DialogLayout.RowSpacing = compact ? 16 : 28;

            ContentGrid.ColumnDefinitions[0].Width = compact ? new GridLength(1, GridUnitType.Star) : new GridLength(240);
            ContentGrid.ColumnDefinitions[1].Width = compact ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            ContentGrid.ColumnSpacing = compact ? 0 : 24;
            ContentGrid.RowSpacing = compact ? 16 : 0;
            Grid.SetColumn(DetailsFields, compact ? 0 : 1);
            Grid.SetRow(DetailsFields, compact ? 1 : 0);

            ChooseCoverButton.Width = ChooseCoverButton.Height = compact ? 120 : 240;
            DetailsFields.Spacing = compact ? 16 : 24;
            NameInput.Height = compact ? 48 : 44;
            DescriptionInput.Height = compact ? 84 : 124;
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
                    ImagePickerPurpose.PlaylistCover,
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
                viewModel.Editor.Playlist.ShowValidation($"Unable to open the selected cover image: {exception.Message}");
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }
    }
}
