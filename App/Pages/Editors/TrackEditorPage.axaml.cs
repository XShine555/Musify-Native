using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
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
        bool _isCompact;

        bool _isInlineDesktop;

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

            SizeChanged += (_, _) => UpdateCoverSize();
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

        public void SetInlineTableLayout(Grid summary, bool isWide)
        {
            InlineEditorGrid.ColumnDefinitions.Clear();
            foreach (var column in summary.ColumnDefinitions)
                InlineEditorGrid.ColumnDefinitions.Add(new ColumnDefinition(column.Width));

            InlineEditorGrid.ColumnSpacing = summary.ColumnSpacing;

            InlineIdentity.ColumnDefinitions.Clear();
            InlineIdentity.ColumnDefinitions.Add(new ColumnDefinition(isWide
                ? summary.ColumnDefinitions[0].Width : new GridLength(InlineCoverButton.Width)));
            InlineIdentity.ColumnDefinitions.Add(new ColumnDefinition(isWide
                ? summary.ColumnDefinitions[1].Width : new GridLength(1, GridUnitType.Star)));
            InlineIdentity.ColumnSpacing = isWide ? 0 : 12;
            Grid.SetColumn(InlineIdentity, isWide ? 0 : 1);
            Grid.SetColumnSpan(InlineIdentity, isWide ? 2 : 1);
            InlineSongText.Margin = isWide ? summary.Children.OfType<TextBlock>().First(title => Grid.GetColumn(title) == 1).Margin : default;
            InlineCoverButton.Margin = isWide
                ? summary.Children.OfType<Border>().First(cover => cover.Classes.Contains("row-cover")).Margin
                : default;
            InlineTitleInput.Margin = isWide ? new Thickness(0, 0, 28, 0) : default;

            InlineWideAuthorPill.IsVisible = isWide;
            InlineCompactArtist.IsVisible = !isWide;
            Grid.SetColumn(InlineTagsInput, isWide ? 3 : 2);
            InlineTagsInput.Margin = new Thickness(isWide ? 16 : 0, 12, 0, 12);
            InlineTagsInput.ItemsAlignment = isWide ? WrapPanelItemsAlignment.End : WrapPanelItemsAlignment.Start;
            Grid.SetColumn(InlineStatusText, isWide ? 4 : 3);
            Grid.SetColumn(InlineAddedText, isWide ? 5 : 0);
            Grid.SetColumn(InlineDurationText, isWide ? 6 : 4);
            Grid.SetColumn(InlineEditorActions, isWide ? 7 : 5);
            InlineAddedText.IsVisible = isWide;
            InlineStatusText.HorizontalAlignment = InlineDurationText.HorizontalAlignment =
                isWide ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            InlineEditorActions.HorizontalAlignment = HorizontalAlignment.Center;
        }

        void ApplyEditorMode()
        {
            MobileEditor.IsVisible = _isCompact;
            InlineDesktopEditor.IsVisible = !_isCompact && _isInlineDesktop;
            DesktopEditor.IsVisible = !_isCompact && !_isInlineDesktop;

            if (ViewModel != null)
                ViewModel.Editor.Track.IsInlineLayout = _isInlineDesktop && !_isCompact;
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
