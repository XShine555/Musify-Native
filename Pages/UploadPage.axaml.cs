using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Native.Shared.Components;
using Native.Core.Models;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class UploadPage : UserControl
{
    private UploadBatchViewModel? _batch;
    private UploadDraftViewModel? _editing;
    private UploadDraftViewModel? _pendingRemoval;
    private UploadAsset? _editorCover;
    private Bitmap? _editorPreview;
    private readonly HashSet<GenrePicker> _preparedPickers = [];
    private readonly Dictionary<UploadDraftViewModel, Bitmap> _previews = [];
    private bool _detached;
    public event Action? EditorVisibilityChanged;
    public bool IsEditorOpen => DraftEditor.IsVisible;
    public bool HasFiles => _batch?.Drafts.Count > 0;
    public UploadBatchViewModel? Batch => _batch;

    public UploadPage()
    {
        InitializeComponent();
        UploadEmpty.ActionCommand = new RelayCommand(() => OnChooseAudioClicked(this, new()));
        DataContextChanged += (_, _) => InitializeBatch();
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        DraftItems.LayoutUpdated += (_, _) => PrepareRows();
        AttachedToVisualTree += async (_, _) =>
        {
            _detached = false;
            if (DataContext is MusifyViewModel root) await root.LoadAvailableGenresAsync();
            PrepareRows();
        };
        DetachedFromVisualTree += (_, _) => { _detached = true; _editorPreview?.Dispose(); _editorPreview = null; foreach (var preview in _previews.Values) preview.Dispose(); _previews.Clear(); };
    }

    private void InitializeBatch()
    {
        if (DataContext is not MusifyViewModel root) return;
        var ownerId = root.CurrentAccountId;
        _batch = new UploadBatchViewModel(async request =>
        {
            if (ownerId is null || ownerId != root.CurrentAccountId) return "Sign in to the account that selected these files.";
            await root.UploadTrackAsync(request, navigateToMusic: false);
            return root.HasError ? root.ErrorMessage : ownerId != root.CurrentAccountId ? "The account changed during upload." : null;
        });
        _batch.PropertyChanged += (_, _) => RefreshBatch();
        DraftItems.ItemsSource = _batch.Drafts;
        RefreshBatch();
    }

    private void RefreshBatch()
    {
        if (_batch is null) return;
        var hasFiles = _batch.Drafts.Count > 0;
        EmptyPanel.IsVisible = !hasFiles;
        ReviewPanel.IsVisible = hasFiles;
        BatchSummary.Text = MobileSummary.Text = _batch.Summary;
        UploadAllButton.IsEnabled = MobileUploadButton.IsEnabled = _batch.CanUpload;
        AddMoreButton.IsEnabled = MobileAddButton.IsEnabled = !_batch.IsBusy;
        DraftItems.IsEnabled = !_batch.IsBusy;
        MobileUploadButton.Content = $"Upload {_batch.ReadyCount} ready";
        UpdateResponsiveLayout();
        EditorVisibilityChanged?.Invoke();
    }

    private void UpdateResponsiveLayout()
    {
        var compact = (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024;
        var hasFiles = _batch?.Drafts.Count > 0;
        PageContent.Margin = compact ? new Thickness(24, hasFiles ? 24 : 16, 24, 24) : new Thickness(24);
        UploadHeader.Subtitle = hasFiles ? compact ? string.Empty : "Add multiple songs, fill in any missing details, and publish them all at once."
            : compact ? "Add audio files to get started." : "Check each file and complete any missing details.";
        UploadEmpty.Description = compact ? "Add files to start your upload." : "Upload audio files to review and prepare them here.";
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
        DraftEditor.HorizontalAlignment = compact ? Avalonia.Layout.HorizontalAlignment.Stretch : Avalonia.Layout.HorizontalAlignment.Right;
        var tableWidth = Math.Max(0, ReviewSurface.Bounds.Width - ReviewSurface.Padding.Left - ReviewSurface.Padding.Right);
        var narrowTable = tableWidth > 0 && tableWidth <= 800;
        var columnStars = narrowTable ? new[] { 10.0, 24, 18, 22, 18, 8 } : new[] { 7.98, 26.04, 20, 24, 14, 7.98 };
        var coverInset = Math.Clamp(tableWidth * 0.02, 12, 32);
        var metaInset = Math.Clamp(tableWidth * 0.01, 8, 16);
        foreach (var row in DraftItems.GetVisualDescendants().OfType<Grid>().Where(grid => grid.Classes.Contains("upload-row")))
        {
            row.Height = compact ? 64 : double.NaN;
            row.MinHeight = compact ? 64 : 72;
            row.Classes.Set("compact", compact);
            row.Margin = new Thickness(0, 0, 0, 8);
            // Desktop proportions and insets follow the web upload table: percentage columns that change at
            // 800 px of table width, and clamp()ed paddings relative to that width.
            for (var column = 0; column < 6; column++)
                row.ColumnDefinitions[column].Width = compact
                    ? column == 0 ? new GridLength(72) : column == 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(0)
                    : new GridLength(columnStars[column], GridUnitType.Star); foreach (var control in row.GetVisualDescendants().OfType<Control>())
            {
                if (control.Classes.Contains("draft-mobile-main") || control.Classes.Contains("draft-mobile-background")) control.IsVisible = compact;
                if (control.Classes.Contains("draft-mobile-remove"))
                    control.IsVisible = compact && control.DataContext is UploadDraftViewModel { Stage: "Error" };
                if (control is Button && control.Classes.Contains("upload-cover")) control.Margin = new Thickness(compact ? 12 : coverInset, 0, 0, 0);
                if (!compact && (control.Classes.Contains("draft-author") || control.Classes.Contains("draft-status") || control is GenrePicker))
                    control.Margin = new Thickness(metaInset, control.Margin.Top, control.Margin.Right, control.Margin.Bottom);
                if (control.Classes.Contains("draft-title") || control.Classes.Contains("draft-author") || control.Classes.Contains("draft-status") || control.Classes.Contains("draft-actions") || control is GenrePicker) control.IsVisible = !compact;
            }
        }
        if (!compact && DraftItems.GetVisualDescendants().OfType<Grid>().FirstOrDefault(grid => grid.Classes.Contains("upload-row")) is { } firstRow)
        {
            for (var index = 0; index < 6; index++) TableHeader.ColumnDefinitions[index].Width = firstRow.ColumnDefinitions[index].Width;
            TableHeader.Children[0].Margin = new Thickness(coverInset, 0, 0, 0);
            for (var index = 2; index <= 4; index++) TableHeader.Children[index].Margin = new Thickness(metaInset, 0, 0, 0);
        }
    }

    private void PrepareRows()
    {
        if (DataContext is not MusifyViewModel root) return;
        foreach (var picker in DraftItems.GetVisualDescendants().OfType<GenrePicker>())
        {
            if (picker.Tag is not UploadDraftViewModel draft || !_preparedPickers.Add(picker)) continue;
            picker.SetOptions(root.AvailableGenres);
            picker.SetSelected(draft.Tags);
            picker.SelectionChanged += (_, _) => draft.Tags = picker.SelectedGenres;
        }
        foreach (var image in DraftItems.GetVisualDescendants().OfType<Image>().Where(image => image.Classes.Contains("draft-cover-preview")))
            if (image.DataContext is UploadDraftViewModel draft && _previews.TryGetValue(draft, out var bitmap)) image.Source = bitmap;
        foreach (var status in DraftItems.GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("draft-status")))
        {
            var tone = status.DataContext is UploadDraftViewModel draft
                ? draft.Stage == "Error" ? "error" : draft.Stage == "Processing" ? "processing" : draft.Stage == "Uploaded" || draft.IsReady ? "ready" : "pending"
                : "pending";
            foreach (var name in new[] { "pending", "ready", "processing", "error" }) status.Classes.Set(name, name == tone);
        }
        UpdateResponsiveLayout();
    }

    private async void OnChooseAudioClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (_batch is null || _batch.IsBusy) return;
        try
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage is null) return;
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose songs",
                AllowMultiple = true,
                FileTypeFilter = [new FilePickerFileType("Audio files") { Patterns = ["*.mp3", "*.wav", "*.flac", "*.m4a", "*.aac", "*.ogg", "*.oga", "*.opus", "*.wma", "*.aiff", "*.aif"] }]
            });
            foreach (var file in files) _batch.Add(await CreateAssetAsync(file, false));
            RefreshBatch();
        }
        catch (Exception exception) { ShowError(exception.Message); }
    }

    private async Task ChooseCoverAsync(UploadDraftViewModel draft)
    {
        try
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage is null || !draft.IsEditable || _batch?.IsBusy == true) return;
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose cover",
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Image files") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"] }]
            });
            if (files.FirstOrDefault() is not { } file) return;
            var asset = await CreateAssetAsync(file, true);
            await using var stream = await asset.OpenRead();
            var bitmap = new Bitmap(stream);
            if (_detached) { bitmap.Dispose(); return; }
            if (_editing == draft)
            {
                EditorCoverPreview.Source = bitmap;
                _editorPreview?.Dispose(); _editorPreview = bitmap; _editorCover = asset;
                return;
            }
            if (_previews.Remove(draft, out var old)) old.Dispose();
            _previews[draft] = bitmap;
            draft.Cover = asset;
            PrepareRows();
        }
        catch (Exception exception) { ShowError(exception.Message); }
    }

    private static async Task<UploadAsset> CreateAssetAsync(IStorageFile file, bool picture)
    {
        var type = Path.GetExtension(file.Name).TrimStart('.').ToLowerInvariant();
        var contentType = type switch { "jpg" or "jpeg" => "image/jpeg", "png" => "image/png", "webp" => "image/webp", "mp3" => "audio/mpeg", "wav" => "audio/wav", "flac" => "audio/flac", "m4a" => "audio/mp4", "aac" => "audio/aac", "ogg" or "oga" => "audio/ogg", "opus" => "audio/opus", "wma" => "audio/x-ms-wma", "aiff" or "aif" => "audio/aiff", _ => string.Empty };
        var size = Convert.ToInt64((await file.GetBasicPropertiesAsync()).Size);
        if (size <= 0 || contentType.Length == 0 || picture != contentType.StartsWith("image/")) throw new InvalidOperationException("Choose a supported file with readable content.");
        if (picture && size > 10 * 1024 * 1024) throw new InvalidOperationException("Choose a cover smaller than 10 MB.");
        return new UploadAsset(file.Name, type, contentType, size, file.OpenReadAsync);
    }

    private async void OnRowCoverClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if ((this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width) <= 1024) { OnEditDraftClicked(sender, eventArgs); return; }
        if (sender is Control { Tag: UploadDraftViewModel draft }) await ChooseCoverAsync(draft);
    }
    private async void OnEditorCoverClicked(object? sender, RoutedEventArgs eventArgs) { if (_editing is { } draft) await ChooseCoverAsync(draft); }
    private void OnEditDraftClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is not Control { Tag: UploadDraftViewModel draft } || DataContext is not MusifyViewModel root || !draft.IsEditable || _batch?.IsBusy == true) return;
        _editing = draft;
        EditorTitle.Text = draft.Title;
        EditorExplicit.IsChecked = draft.IsExplicit;
        EditorGenres.SetOptions(root.AvailableGenres);
        EditorGenres.SetSelected(draft.Tags);
        EditorFileCount.Text = $"File {_batch!.Drafts.IndexOf(draft) + 1} of {_batch.Drafts.Count}";
        EditorCoverPreview.Source = _previews.GetValueOrDefault(draft);
        EditorError.IsVisible = false;
        DraftEditor.IsVisible = true;
        EditorVisibilityChanged?.Invoke();
    }
    private void OnSaveEditorClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (_editing is null) return;
        if (string.IsNullOrWhiteSpace(EditorTitle.Text)) { EditorError.Text = "Enter a song title."; EditorError.IsVisible = true; return; }
        _editing.Title = EditorTitle.Text.Trim(); _editing.Tags = EditorGenres.SelectedGenres; _editing.IsExplicit = EditorExplicit.IsChecked == true;
        if (_editorCover is not null && _editorPreview is not null)
        {
            _editing.Cover = _editorCover;
            if (_previews.Remove(_editing, out var previous)) previous.Dispose();
            _previews[_editing] = _editorPreview;
            _editorPreview = null; _editorCover = null;
            PrepareRows();
        }
        foreach (var picker in _preparedPickers.Where(picker => picker.Tag == _editing)) picker.SetSelected(_editing.Tags);
        CloseEditor();
    }
    private void OnCloseEditorClicked(object? sender, RoutedEventArgs eventArgs) => CloseEditor();
    private void CloseEditor()
    {
        DraftEditor.IsVisible = false; _editing = null;
        EditorCoverPreview.Source = null;
        _editorPreview?.Dispose(); _editorPreview = null; _editorCover = null;
        EditorVisibilityChanged?.Invoke();
    }
    private void OnRemoveDraftClicked(object? sender, RoutedEventArgs eventArgs) { if (sender is Control { Tag: UploadDraftViewModel draft }) RequestRemoval(draft); }
    private void OnRemoveEditorClicked(object? sender, RoutedEventArgs eventArgs) { if (_editing is { } draft) RequestRemoval(draft); }
    private void RequestRemoval(UploadDraftViewModel draft) { if (_batch?.IsBusy == true) return; _pendingRemoval = draft; RemoveConfirmation.Message = $"Remove ‘{draft.Title}’ from this upload?"; RemoveConfirmation.IsOpen = true; }
    private void OnRemoveConfirmed(object? sender, EventArgs eventArgs) { if (_pendingRemoval is not { } draft) return; _batch?.Remove(draft); if (_editing == draft) CloseEditor(); if (_previews.Remove(draft, out var preview)) preview.Dispose(); _pendingRemoval = null; RefreshBatch(); }
    private async void OnUploadClicked(object? sender, RoutedEventArgs eventArgs) { if (_batch is null) return; ValidationMessage.IsVisible = false; await _batch.UploadReadyAsync(); if (_batch.Drafts.FirstOrDefault(draft => draft.Error is not null) is { } failed) ShowError(failed.Error!); }
    private void ShowError(string message) { ValidationMessage.Text = message; ValidationMessage.IsVisible = true; }
}
