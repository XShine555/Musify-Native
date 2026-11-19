using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Native.Core.Features.Library;
using Native.Core.Services.Ui;
using Native.Core.Shared;
using Native.Shared.Components;

namespace Native.Features.Editors
{
    public partial class TrackEditorPage : UserControl, IDisposable
    {
        bool _isCompact;

        bool _isInlineDesktop;

        bool? _inlineWideLayout;

        bool? _inlineWideModeOverride;

        Bitmap? _preview;

        CancellationTokenSource? _filePickerCancellation;

        public IFilePickerService? FilePickerService { get; set; }

        public TrackEditorPage()
        {
            InitializeComponent();
            SetResponsiveMode(isCompact: false);
            DataContextChanged += (_, _) => InitializeFields();

            AttachedToVisualTree += (_, _) => EventTask.RunTraced("Load track editor genres", LoadGenreOptionsAsync);

            DetachedFromVisualTree += (_, _) => _filePickerCancellation?.Cancel();
            MobileCoverButton.SizeChanged += (_, _) => UpdateCoverSize();

            SizeChanged += (_, _) =>
            {
                ApplyInlineGridLayout();
                UpdateCoverSize();
            };
        }

        async Task LoadGenreOptionsAsync()
        {
            var root = DataContext as LibraryViewModel;
            if (root == null)
                return;

            await root.LoadAvailableGenresAsync();
            MobileTagsInput.SetOptions(root.AvailableGenres);
            DesktopTagsInput.SetOptions(root.AvailableGenres);
            InlineTagsInput.SetOptions(root.AvailableGenres);
        }

        public void Dispose()
        {
            _filePickerCancellation?.Cancel();

            MobileCoverPreview.Source = DesktopCoverPreview.Source = InlineCoverPreview.Source = null;
            _preview?.Dispose();
            _preview = null;
        }

        public void SetResponsiveMode(bool isCompact)
        {
            _isCompact = isCompact;
            ApplyEditorMode();
            UpdateCoverSize();
        }

        public void SetInlineDesktopMode(bool isInline)
        {
            _isInlineDesktop = isInline;
            ApplyEditorMode();
            UpdateCoverSize();
        }

        public void SetInlineWideMode(bool isWide)
        {
            if (_inlineWideModeOverride == isWide)
                return;

            _inlineWideModeOverride = isWide;
            ApplyInlineGridLayout();
        }

        void ApplyEditorMode()
        {
            ApplyInlineGridLayout();

            MobileEditor.IsVisible = _isCompact;
            InlineDesktopEditor.IsVisible = !_isCompact && _isInlineDesktop;
            DesktopEditor.IsVisible = !_isCompact && !_isInlineDesktop;

            var viewModel = DataContext as LibraryViewModel;
            if (viewModel != null)
                viewModel.Editor.Track.IsInlineLayout = _isInlineDesktop && !_isCompact;
        }

        void ApplyInlineGridLayout()
        {
            if (InlineEditorGrid == null)
                return;

            var wide = !_isCompact
                && _isInlineDesktop
                && (_inlineWideModeOverride ?? InlineEditorGrid.Bounds.Width >= 1100);
            if (_inlineWideLayout == wide)
                return;

            _inlineWideLayout = wide;
            InlineDesktopEditor.Padding = wide ? new Avalonia.Thickness(0, 12) : new Avalonia.Thickness(12);
            InlineEditorGrid.ColumnSpacing = wide ? 0 : 8;

            var weights = new[] { 7.98005, 16.591334, 12.99096, 12.99096, 12.99096, 12.99096, 12.99096, 10.473815 };
            InlineEditorGrid.ColumnDefinitions.Clear();
            if (wide)
            {
                foreach (var weight in weights)
                    InlineEditorGrid.ColumnDefinitions.Add(
                        new ColumnDefinition(new GridLength(weight, GridUnitType.Star)));
            }
            else
            {
                InlineEditorGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(48)));
                InlineEditorGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(2, GridUnitType.Star)));
                InlineEditorGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
                InlineEditorGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(120)));
                InlineEditorGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(40)));
                InlineEditorGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(112)));
            }

            InlineWideAuthorPill.IsVisible = wide;
            InlineCompactArtist.IsVisible = !wide;
            Grid.SetColumn(InlineTagsInput, wide ? 3 : 2);
            Grid.SetColumn(InlineStatusText, wide ? 4 : 3);
            Grid.SetColumn(InlineAddedText, wide ? 5 : 0);
            Grid.SetColumn(InlineDurationText, wide ? 6 : 4);
            Grid.SetColumn(InlineEditorActions, wide ? 7 : 5);
            Grid.SetColumnSpan(InlineValidationMessage, wide ? 8 : 6);
            InlineAddedText.IsVisible = wide;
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
                    ImagePickerPurpose.TrackCover,
                    pickerCancellation.Token);
                if (selectedAsset != null && !pickerCancellation.IsCancellationRequested)
                {
                    await using var stream = await selectedAsset.OpenRead();
                    var preview = new Bitmap(stream);

                    if (pickerCancellation.IsCancellationRequested || TopLevel.GetTopLevel(this) == null)
                    {
                        preview.Dispose();
                        return;
                    }

                    viewModel.Editor.Track.SetCover(selectedAsset);
                    MobileCoverPreview.Source = DesktopCoverPreview.Source = InlineCoverPreview.Source = preview;
                    _preview?.Dispose();
                    _preview = preview;
                }
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                viewModel.Editor.Track.ShowValidation($"Unable to open the selected cover image: {exception.Message}");
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }

        void InitializeFields()
        {
            var viewModel = DataContext as LibraryViewModel;
            if (viewModel == null || viewModel.Editor.SelectedTrack == null)
                return;

            var editor = viewModel.Editor.Track;
            MobileTagsInput.SetSelected(editor.Tags);
            DesktopTagsInput.SetSelected(editor.Tags);
            InlineTagsInput.SetSelected(editor.Tags);

            MobileCoverPreview.Source = DesktopCoverPreview.Source = InlineCoverPreview.Source = null;
            _preview?.Dispose();
            _preview = null;

            editor.IsInlineLayout = _isInlineDesktop && !_isCompact;
            ApplyInlineGridLayout();
        }

        // The genre pickers are imperative controls; each one's selection is mirrored into the shared editor state.
        void OnGenresChanged(object? sender, EventArgs eventArgs)
        {
            var picker = sender as GenrePicker;
            var viewModel = DataContext as LibraryViewModel;
            if (picker != null && viewModel != null)
                viewModel.Editor.Track.Tags = picker.SelectedGenres;
        }

        void UpdateCoverSize()
        {
            if (!_isCompact || MobileEditor.Bounds.Width <= 0)
                return;

            var size = Math.Min(200, Math.Max(160, (MobileEditor.Bounds.Width - 48) * 0.6));
            MobileCoverButton.Width = size;
            MobileCoverButton.Height = size;
            MobileCoverFrame.Width = size;
            MobileCoverFrame.Height = size;
        }
    }
}
