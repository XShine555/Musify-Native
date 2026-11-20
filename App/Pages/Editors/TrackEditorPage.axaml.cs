using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Shared;
using Musify.Native.Shared.Components;

namespace Musify.Native.Pages.Editors
{
    public partial class TrackEditorPage : View<LibraryViewModel>, IDisposable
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

            AttachedToVisualTree += (_, _) => BackgroundTasks.Run(
                token => LoadGenreOptionsAsync(token),
                "Load track editor genres");

            DetachedFromVisualTree += (_, _) => _filePickerCancellation?.Cancel();
            MobileCoverButton.SizeChanged += (_, _) => UpdateCoverSize();

            SizeChanged += (_, _) =>
            {
                ApplyInlineGridLayout();
                UpdateCoverSize();
            };
        }

        async Task LoadGenreOptionsAsync(CancellationToken cancellationToken)
        {
            var root = ViewModel;
            if (root == null)
                return;

            await root.LoadAvailableGenresAsync(cancellationToken);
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

            if (ViewModel != null)
                ViewModel.Editor.Track.IsInlineLayout = _isInlineDesktop && !_isCompact;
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
            MobileTagsInput.SetSelected(editor.Tags);
            DesktopTagsInput.SetSelected(editor.Tags);
            InlineTagsInput.SetSelected(editor.Tags);

            MobileCoverPreview.Source = DesktopCoverPreview.Source = InlineCoverPreview.Source = null;
            _preview?.Dispose();
            _preview = null;

            editor.IsInlineLayout = _isInlineDesktop && !_isCompact;
            ApplyInlineGridLayout();
        }

        void OnGenresChanged(object? sender, EventArgs eventArgs)
        {
            if (sender is GenrePicker picker && ViewModel != null)
                ViewModel.Editor.Track.Tags = picker.SelectedGenres;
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
