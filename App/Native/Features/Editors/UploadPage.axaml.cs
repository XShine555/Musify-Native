using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Features.Editors;
using Native.Core.Services.Ui;
using Native.Core.Shared;
using Native.Core.ViewModels;
using Native.Shared.Components;

namespace Native.Features.Editors
{
    public partial class UploadPage : UserControl
    {
        Bitmap? _editorPreview;

        readonly HashSet<GenrePicker> _preparedPickers = [];

        readonly Dictionary<UploadDraftViewModel, Bitmap> _previews = [];

        bool _detached;

        CancellationTokenSource? _filePickerCancellation;

        public event Action? EditorVisibilityChanged;

        public bool IsEditorOpen => Vm?.Editor.IsOpen == true;

        public bool HasFiles => Vm?.Batch.HasDrafts == true;

        public UploadBatchViewModel? Batch => Vm?.Batch;

        public IFilePickerService? FilePickerService { get; set; }

        UploadViewModel? Vm => DataContext as UploadViewModel;

        public UploadPage()
        {
            InitializeComponent();
            UploadEmpty.ActionCommand = new RelayCommand(() => OnChooseAudioClicked(this, new RoutedEventArgs()));
            DataContextChanged += (_, _) => AttachViewModel();
            SizeChanged += (_, _) => UpdateResponsiveLayout();
            DraftItems.LayoutUpdated += (_, _) => PrepareRows();

            EditorGenres.SelectionChanged += (_, _) =>
            {
                var viewModel = Vm;
                if (viewModel != null)
                    viewModel.Editor.Tags = EditorGenres.SelectedGenres;
            };

            AttachedToVisualTree += (_, _) => EventTask.RunTraced("Prepare upload page", PrepareAttachedPageAsync);

            DetachedFromVisualTree += (_, _) =>
            {
                _detached = true;
                _filePickerCancellation?.Cancel();

                _editorPreview?.Dispose();
                _editorPreview = null;

                foreach (var preview in _previews.Values)
                    preview.Dispose();
                _previews.Clear();
            };
        }

        void AttachViewModel()
        {
            var viewModel = Vm;
            if (viewModel == null)
                return;

            viewModel.Batch.PropertyChanged += (_, _) => RefreshLayout();
            viewModel.Editor.Closed += OnEditorClosed;
            RefreshLayout();
        }

        void RefreshLayout()
        {
            UpdateResponsiveLayout();
            EditorVisibilityChanged?.Invoke();
        }

        void OnEditorClosed()
        {
            EditorCoverPreview.Source = null;
            _editorPreview?.Dispose();
            _editorPreview = null;

            EditorVisibilityChanged?.Invoke();
        }

        void UpdateResponsiveLayout()
        {
            var compact =
                (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024;
            var hasFiles = Vm?.Batch.HasDrafts == true;

            PageContent.Margin = compact ? new Thickness(24, hasFiles ? 24 : 16, 24, 24) : new Thickness(24);
            UploadHeader.Subtitle = hasFiles
                ? compact ? string.Empty : "Add multiple songs, fill in any missing details, and publish them all at once."
                : compact ? "Add audio files to get started." : "Check each file and complete any missing details.";
            UploadEmpty.Description = compact
                ? "Add files to start your upload."
                : "Upload audio files to review and prepare them here.";
            UploadEmpty.BadgeTone = compact ? "Raised" : "on-raised";
            HeaderActions.IsVisible = hasFiles && !compact;
            MobileActions.IsVisible = hasFiles && compact;
            TableHeader.IsVisible = !compact;
            MainHeading.IsVisible = !compact || !hasFiles;
            MobileReviewHeading.IsVisible = compact && hasFiles;
            BatchSummary.IsVisible = false;
            ReviewSurface.Padding = compact ? new Thickness(0) : new Thickness(12, 12, 12, 24);
            ReviewSurface.Classes.Set("compact", compact);
            ReviewPanel.RowDefinitions[0].Height = new GridLength(0);
            ReviewPanel.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);
            ReviewPanel.RowDefinitions[2].Height = GridLength.Auto;
            ReviewPanel.RowSpacing = 0;
            MobileActions.Margin = new Thickness(0, 8, 0, 0);

            DraftEditor.CornerRadius = new CornerRadius(compact ? 0 : 16);
            DraftEditor.Padding = compact ? new Thickness(24, 0, 24, 32) : new Thickness(24);
            DraftEditor.Classes.Set("compact", compact);
            DesktopEditorHeading.IsVisible = !compact;
            MobileEditorHeading.IsVisible = compact;
            EditorLayout.RowDefinitions[0].Height = new GridLength(compact ? 80 : 60);
            EditorLayout.RowSpacing = compact ? 0 : 16;
            EditorBody.Spacing = compact ? 0 : 16;
            EditorGenres.MinHeight = compact ? 52 : 42;
            EditorCoverButton.Width = EditorCoverButton.Height = compact ? 128 : 136;
            EditorCoverButton.Margin = compact ? new Thickness(0, 39, 0, 32) : new Thickness(0);
            DraftEditor.MaxWidth = compact ? double.PositiveInfinity : 500;
            DraftEditor.HorizontalAlignment = compact
                ? Avalonia.Layout.HorizontalAlignment.Stretch
                : Avalonia.Layout.HorizontalAlignment.Right;

            var tableWidth = Math.Max(
                0,
                ReviewSurface.Bounds.Width - ReviewSurface.Padding.Left - ReviewSurface.Padding.Right);
            var narrowTable = tableWidth > 0 && tableWidth <= 800;
            var columnStars = narrowTable ? new[] { 10.0, 24, 18, 22, 18, 8 } : new[] { 7.98, 26.04, 20, 24, 14, 7.98 };
            var coverInset = Math.Clamp(tableWidth * 0.02, 12, 32);
            var metaInset = Math.Clamp(tableWidth * 0.01, 8, 16);

            foreach (var row in DraftItems
                .GetVisualDescendants()
                .OfType<Grid>()
                .Where(grid => grid.Classes.Contains("upload-row")))
            {
                row.Height = compact ? 64 : double.NaN;
                row.MinHeight = compact ? 64 : 72;
                row.Classes.Set("compact", compact);
                row.Margin = new Thickness(0, 0, 0, 8);
                // Desktop proportions and insets follow the web upload table: percentage columns that change at
                // 800 px of table width, and clamp()ed paddings relative to that width.
                for (var column = 0; column < 6; column++)
                    row.ColumnDefinitions[column].Width = compact
                        ? column == 0
                            ? new GridLength(72)
                            : column == 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(0)
                        : new GridLength(columnStars[column], GridUnitType.Star);

                foreach (var control in row.GetVisualDescendants().OfType<Control>())
                {
                    if (control.Classes.Contains("draft-mobile-main")
                        || control.Classes.Contains("draft-mobile-background"))
                        control.IsVisible = compact;
                    if (control.Classes.Contains("draft-mobile-remove"))
                        control.IsVisible = compact && (control.DataContext as UploadDraftViewModel)?.Stage == "Error";
                    if ((control as Button) != null && control.Classes.Contains("upload-cover"))
                        control.Margin = new Thickness(compact ? 12 : coverInset, 0, 0, 0);
                    if (!compact
                        && (control.Classes.Contains("draft-author")
                            || control.Classes.Contains("draft-status")
                            || (control as GenrePicker) != null))
                        control.Margin = new Thickness(
                            metaInset,
                            control.Margin.Top,
                            control.Margin.Right,
                            control.Margin.Bottom);
                    if (control.Classes.Contains("draft-title")
                        || control.Classes.Contains("draft-author")
                        || control.Classes.Contains("draft-status")
                        || control.Classes.Contains("draft-actions")
                        || (control as GenrePicker) != null)
                        control.IsVisible = !compact;
                }
            }

            var firstRow = DraftItems
                .GetVisualDescendants()
                .OfType<Grid>()
                .FirstOrDefault(grid => grid.Classes.Contains("upload-row"));
            if (!compact && firstRow != null)
            {
                for (var index = 0; index < 6; index++)
                    TableHeader.ColumnDefinitions[index].Width = firstRow.ColumnDefinitions[index].Width;
                TableHeader.Children[0].Margin = new Thickness(coverInset, 0, 0, 0);
                for (var index = 2; index <= 4; index++)
                    TableHeader.Children[index].Margin = new Thickness(metaInset, 0, 0, 0);
            }
        }

        async Task PrepareAttachedPageAsync()
        {
            _detached = false;

            var viewModel = Vm;
            if (viewModel != null)
                await viewModel.Library.LoadAvailableGenresAsync();

            PrepareRows();
        }

        void PrepareRows()
        {
            var viewModel = Vm;
            if (viewModel == null)
                return;

            foreach (var picker in DraftItems.GetVisualDescendants().OfType<GenrePicker>())
            {
                var draft = picker.Tag as UploadDraftViewModel;
                if (draft == null || !_preparedPickers.Add(picker))
                    continue;
                picker.SetOptions(viewModel.Library.AvailableGenres);
                picker.SetSelected(draft.Tags);
                picker.SelectionChanged += (_, _) => draft.Tags = picker.SelectedGenres;
            }

            foreach (var image in DraftItems
                .GetVisualDescendants()
                .OfType<Image>()
                .Where(image => image.Classes.Contains("draft-cover-preview")))
            {
                var draft = image.DataContext as UploadDraftViewModel;
                if (draft != null && _previews.TryGetValue(draft, out var bitmap))
                    image.Source = bitmap;
            }

            foreach (var status in DraftItems
                .GetVisualDescendants()
                .OfType<Border>()
                .Where(border => border.Classes.Contains("draft-status")))
            {
                var draft = status.DataContext as UploadDraftViewModel;
                var tone = draft != null
                    ? draft.Stage == "Error"
                        ? "error"
                        : draft.Stage == "Processing"
                            ? "processing"
                            : draft.Stage == "Uploaded" || draft.IsReady
                                ? "ready"
                                : "pending"
                    : "pending";
                foreach (var name in new[] { "pending", "ready", "processing", "error" })
                    status.Classes.Set(name, name == tone);
            }

            UpdateResponsiveLayout();
        }

        void OnChooseAudioClicked(object? sender, RoutedEventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnChooseAudioClicked), ChooseAudioAsync);
        }

        async Task ChooseAudioAsync()
        {
            var viewModel = Vm;
            var filePicker = FilePickerService;
            if (viewModel == null || viewModel.Batch.IsBusy || filePicker == null)
                return;

            _filePickerCancellation?.Cancel();
            using var pickerCancellation = new CancellationTokenSource();
            _filePickerCancellation = pickerCancellation;
            try
            {
                await foreach (var asset in filePicker.PickAudioFilesAsync(pickerCancellation.Token))
                {
                    if (_detached || pickerCancellation.IsCancellationRequested)
                        break;

                    viewModel.Batch.Add(asset);
                }
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                ShowError(exception.Message);
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
                if (!_detached)
                    RefreshLayout();
            }
        }

        async Task ChooseCoverAsync(UploadDraftViewModel draft)
        {
            var filePicker = FilePickerService;
            if (!draft.IsEditable || Vm?.Batch.IsBusy == true || filePicker == null)
                return;

            _filePickerCancellation?.Cancel();
            using var pickerCancellation = new CancellationTokenSource();
            _filePickerCancellation = pickerCancellation;
            try
            {
                var asset = await filePicker.PickImageAsync(ImagePickerPurpose.UploadCover, pickerCancellation.Token);
                if (asset == null || _detached || pickerCancellation.IsCancellationRequested)
                    return;

                await using var stream = await asset.OpenRead();
                var bitmap = new Bitmap(stream);

                if (_detached || pickerCancellation.IsCancellationRequested)
                {
                    bitmap.Dispose();
                    return;
                }

                var viewModel = Vm;
                if (viewModel != null && ReferenceEquals(viewModel.Editor.Draft, draft))
                {
                    EditorCoverPreview.Source = bitmap;
                    _editorPreview?.Dispose();
                    _editorPreview = bitmap;
                    viewModel.Editor.SetCover(asset);
                    return;
                }

                if (_previews.Remove(draft, out var old))
                    old.Dispose();
                _previews[draft] = bitmap;
                draft.Cover = asset;

                PrepareRows();
            }
            catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                ShowError(exception.Message);
            }
            finally
            {
                if (ReferenceEquals(_filePickerCancellation, pickerCancellation))
                    _filePickerCancellation = null;
            }
        }

        void OnRowCoverClicked(object? sender, RoutedEventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnRowCoverClicked), () => ChooseRowCoverAsync(sender, eventArgs));
        }

        async Task ChooseRowCoverAsync(object? sender, RoutedEventArgs eventArgs)
        {
            if ((this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024)
            {
                OnEditDraftClicked(sender, eventArgs);
                return;
            }

            var draft = (sender as Control)?.Tag as UploadDraftViewModel;
            if (draft != null)
                await ChooseCoverAsync(draft);
        }

        void OnEditorCoverClicked(object? sender, RoutedEventArgs eventArgs)
        {
            EventTask.RunTraced(nameof(OnEditorCoverClicked), ChooseEditorCoverAsync);
        }

        async Task ChooseEditorCoverAsync()
        {
            var draft = Vm?.Editor.Draft;
            if (draft != null)
                await ChooseCoverAsync(draft);
        }

        void OnEditDraftClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var draft = (sender as Control)?.Tag as UploadDraftViewModel;
            var viewModel = Vm;
            if (draft == null || viewModel == null || !viewModel.OpenEditor(draft))
                return;

            EditorGenres.SetOptions(viewModel.Library.AvailableGenres);
            EditorGenres.SetSelected(draft.Tags);
            EditorCoverPreview.Source = _previews.GetValueOrDefault(draft);

            EditorVisibilityChanged?.Invoke();
        }

        void OnSaveEditorClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var viewModel = Vm;
            if (viewModel == null || !viewModel.Editor.TrySave())
                return;

            var draft = viewModel.Editor.Draft;
            if (draft == null)
                return;

            var preview = _editorPreview;
            if (preview != null)
            {
                if (_previews.Remove(draft, out var previous))
                    previous.Dispose();
                _previews[draft] = preview;
                _editorPreview = null;
                PrepareRows();
            }

            foreach (var picker in _preparedPickers.Where(picker => picker.Tag == draft))
                picker.SetSelected(draft.Tags);

            viewModel.Editor.Close();
        }

        void OnRemoveDraftClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var draft = (sender as Control)?.Tag as UploadDraftViewModel;
            if (draft != null)
                Vm?.RequestRemoval(draft);
        }

        void OnRemoveEditorClicked(object? sender, RoutedEventArgs eventArgs)
        {
            var viewModel = Vm;
            var draft = viewModel?.Editor.Draft;
            if (viewModel != null && draft != null)
                viewModel.RequestRemoval(draft);
        }

        void OnRemoveConfirmed(object? sender, EventArgs eventArgs)
        {
            var removed = Vm?.ConfirmRemoval();
            if (removed == null)
                return;

            if (_previews.Remove(removed, out var preview))
                preview.Dispose();
        }

        void ShowError(string message) => Vm?.ShowError(message);
    }
}
