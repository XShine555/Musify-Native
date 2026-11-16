using Avalonia.Controls;
using Avalonia.Media.Imaging;
using System.Globalization;
using Native.Shared.Components;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class TrackEditorPage : UserControl, IDisposable
{
    private UploadAsset? _coverAsset;
    private bool _isSaving;
    private bool _isCompact;
    private bool _isInlineDesktop;
    private bool? _inlineWideLayout;
    private bool? _inlineWideModeOverride;
    private Bitmap? _preview;
    private CancellationTokenSource? _filePickerCancellation;
    private TextBox _activeTitleInput = null!;
    private GenrePicker _activeTagsInput = null!;
    private TextBlock _activeValidationMessage = null!;
    private Button _activeSaveButton = null!;
    private Image _activeCoverPreview = null!;

    public IFilePickerService? FilePickerService { get; set; }

    public TrackEditorPage()
    {
        InitializeComponent();
        SetResponsiveMode(false);
        DataContextChanged += (_, _) => InitializeFields();
        AttachedToVisualTree += async (_, _) =>
        {
            if (DataContext is LibraryViewModel root)
            {
                await root.LoadAvailableGenresAsync();
                MobileTagsInput.SetOptions(root.AvailableGenres);
                DesktopTagsInput.SetOptions(root.AvailableGenres);
                InlineTagsInput.SetOptions(root.AvailableGenres);
            }
        };
        DetachedFromVisualTree += (_, _) => _filePickerCancellation?.Cancel();
        MobileCoverButton.SizeChanged += (_, _) => UpdateCoverSize();
        SizeChanged += (_, _) => { ApplyInlineGridLayout(); UpdateCoverSize(); };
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
        UpdateSaveState();
        UpdateCoverSize();
    }

    public void SetInlineDesktopMode(bool isInline)
    {
        _isInlineDesktop = isInline;
        ApplyEditorMode();
        UpdateSaveState();
        UpdateCoverSize();
    }

    public void SetInlineWideMode(bool isWide)
    {
        if (_inlineWideModeOverride == isWide) return;
        _inlineWideModeOverride = isWide;
        ApplyInlineGridLayout();
    }

    private void ApplyEditorMode()
    {
        ApplyInlineGridLayout();
        var nextTitleInput = _isCompact ? MobileTitleInput : _isInlineDesktop ? InlineTitleInput : DesktopTitleInput;
        var nextTagsInput = _isCompact ? MobileTagsInput : _isInlineDesktop ? InlineTagsInput : DesktopTagsInput;
        var nextValidationMessage = _isCompact ? MobileValidationMessage : _isInlineDesktop ? InlineValidationMessage : DesktopValidationMessage;
        var nextCoverPreview = _isCompact ? MobileCoverPreview : _isInlineDesktop ? InlineCoverPreview : DesktopCoverPreview;
        if (_activeTitleInput is not null && !ReferenceEquals(_activeTitleInput, nextTitleInput))
        {
            nextTitleInput.Text = _activeTitleInput.Text;
            nextTagsInput.SetSelected(_activeTagsInput.SelectedGenres);
            nextValidationMessage.Text = _activeValidationMessage.Text;
            nextValidationMessage.IsVisible = _activeValidationMessage.IsVisible;
            nextCoverPreview.Source = _preview;
            if (_isCompact && _preview is not null) MobileCoverPlaceholder.IsVisible = false;
        }
        MobileEditor.IsVisible = _isCompact;
        InlineDesktopEditor.IsVisible = !_isCompact && _isInlineDesktop;
        DesktopEditor.IsVisible = !_isCompact && !_isInlineDesktop;
        _activeTitleInput = _isCompact ? MobileTitleInput : _isInlineDesktop ? InlineTitleInput : DesktopTitleInput;
        _activeTagsInput = _isCompact ? MobileTagsInput : _isInlineDesktop ? InlineTagsInput : DesktopTagsInput;
        _activeValidationMessage = _isCompact ? MobileValidationMessage : _isInlineDesktop ? InlineValidationMessage : DesktopValidationMessage;
        _activeSaveButton = _isCompact ? MobileSaveButton : _isInlineDesktop ? InlineSaveButton : DesktopSaveButton;
        _activeCoverPreview = _isCompact ? MobileCoverPreview : _isInlineDesktop ? InlineCoverPreview : DesktopCoverPreview;
    }

    private void ApplyInlineGridLayout()
    {
        if (InlineEditorGrid is null) return;
        var wide = !_isCompact && _isInlineDesktop && (_inlineWideModeOverride ?? InlineEditorGrid.Bounds.Width >= 1100);
        if (_inlineWideLayout == wide) return;
        _inlineWideLayout = wide;
        InlineDesktopEditor.Padding = wide ? new Avalonia.Thickness(0, 12) : new Avalonia.Thickness(12);
        InlineEditorGrid.ColumnSpacing = wide ? 0 : 8;
        var weights = new[] { 7.98005, 16.591334, 12.99096, 12.99096, 12.99096, 12.99096, 12.99096, 10.473815 };
        InlineEditorGrid.ColumnDefinitions.Clear();
        if (wide)
        {
            foreach (var weight in weights) InlineEditorGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(weight, GridUnitType.Star)));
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
        if (DataContext is LibraryViewModel { Editor.SelectedTrack: { } selectedTrack })
        {
            var createdAt = selectedTrack.Track.CreatedAt;
            var utcDate = createdAt.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(createdAt, DateTimeKind.Utc) : createdAt.ToUniversalTime();
            InlineAddedText.Text = utcDate.ToString("MMM d, yyyy", CultureInfo.GetCultureInfo("en-US"));
        }
    }

    private async void OnChooseCoverClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (FilePickerService is not { } filePicker) return;
        _filePickerCancellation?.Cancel();
        using var pickerCancellation = new CancellationTokenSource();
        _filePickerCancellation = pickerCancellation;
        try
        {
            if (await filePicker.PickImageAsync(ImagePickerPurpose.TrackCover, pickerCancellation.Token) is { } selectedAsset &&
                !pickerCancellation.IsCancellationRequested)
            {
                await using var stream = await selectedAsset.OpenRead();
                var preview = new Bitmap(stream);
                if (pickerCancellation.IsCancellationRequested || TopLevel.GetTopLevel(this) is null) { preview.Dispose(); return; }
                _coverAsset = selectedAsset;
                _activeCoverPreview.Source = preview;
                if (_isCompact) MobileCoverPlaceholder.IsVisible = false;
                _preview?.Dispose();
                _preview = preview;
            }
        }
        catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested) { }
        catch (Exception exception)
        {
            ShowError($"Unable to open the selected cover image: {exception.Message}");
        }
        finally
        {
            if (ReferenceEquals(_filePickerCancellation, pickerCancellation)) _filePickerCancellation = null;
        }
    }

    private void InitializeFields()
    {
        if (DataContext is not LibraryViewModel { Editor.SelectedTrack: { } track } root) return;

        MobileTitleInput.Text = DesktopTitleInput.Text = InlineTitleInput.Text = track.Title;
        MobileTagsInput.SetSelected(track.Track.Tags);
        DesktopTagsInput.SetSelected(track.Track.Tags);
        InlineTagsInput.SetSelected(track.Track.Tags);
        DesktopExplicitIndicator.IsChecked = track.Track.IsExplicit;
        DesktopSongIndex.Text = $"Song {root.MyTracks.IndexOf(track) + 1} of {root.MyTracks.Count}";
        MobileCoverPlaceholder.IsVisible = string.IsNullOrWhiteSpace(track.CoverUrl);
        _coverAsset = null;
        MobileCoverPreview.Source = DesktopCoverPreview.Source = InlineCoverPreview.Source = null;
        _preview?.Dispose();
        _preview = null;
        ApplyInlineGridLayout();
        UpdateSaveState();
    }

    private void OnTitleChanged(object? sender, TextChangedEventArgs eventArgs) => UpdateSaveState();

    private void OnMetadataChanged(object? sender, EventArgs eventArgs) => UpdateSaveState();

    private void UpdateSaveState()
    {
        var valid = !string.IsNullOrWhiteSpace(_activeTitleInput?.Text) && _activeTagsInput?.SelectedGenres.Count > 0;
        var canSave = valid && !_isSaving && DataContext is LibraryViewModel { Editor.SelectedTrack: not null, IsLoading: false };
        if (_activeSaveButton is not null)
        {
            _activeSaveButton.IsEnabled = canSave;
            _activeSaveButton.Content = _isSaving ? "Saving..." : _isInlineDesktop && !_isCompact ? "Save" : "Save changes";
        }
    }

    private void UpdateCoverSize()
    {
        if (!_isCompact || MobileEditor.Bounds.Width <= 0) return;
        var size = Math.Min(200, Math.Max(160, (MobileEditor.Bounds.Width - 48) * 0.6));
        MobileCoverButton.Width = size;
        MobileCoverButton.Height = size;
        MobileCoverFrame.Width = size;
        MobileCoverFrame.Height = size;
    }

    private async void OnSaveClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (DataContext is not LibraryViewModel { Editor.SelectedTrack: { } track } viewModel)
        {
            ShowError("Choose one of your uploaded songs to edit.");
            return;
        }

        var title = _activeTitleInput.Text?.Trim();
        var tags = _activeTagsInput.SelectedGenres;
        if (string.IsNullOrWhiteSpace(title))
        {
            ShowError("Enter a song title.");
            return;
        }
        if (tags.Count == 0)
        {
            ShowError("Select at least one genre.");
            return;
        }

        if (viewModel.IsLoading || _isSaving) return;
        ClearError();
        _isSaving = true;
        UpdateSaveState();
        try
        {
            var coverAsset = _coverAsset;
            if (coverAsset is null)
            {
                await viewModel.UpdateTrackAsync(track.Id, new TrackUpdateRequest(title, tags, null));
            }
            else
            {
                if (coverAsset.SizeBytes <= 0)
                {
                    ShowError("The selected cover image has no readable content.");
                    return;
                }

                await using var content = await coverAsset.OpenRead();
                await viewModel.UpdateTrackWithCoverAsync(track.Id, title, tags,
                    new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes), content);
            }

            if (viewModel.HasError)
            {
                ShowError(viewModel.ErrorMessage);
                return;
            }

            viewModel.Editor.CancelEditorCommand.Execute(null);
        }
        catch (Exception exception)
        {
            ShowError($"Unable to save changes: {exception.Message}");
        }
        finally
        {
            _isSaving = false;
            UpdateSaveState();
        }
    }

    private void ShowError(string message)
    {
        _activeValidationMessage.Text = message;
        _activeValidationMessage.IsVisible = true;
    }

    private void ClearError()
    {
        MobileValidationMessage.Text = DesktopValidationMessage.Text = string.Empty;
        InlineValidationMessage.Text = string.Empty;
        MobileValidationMessage.IsVisible = DesktopValidationMessage.IsVisible = InlineValidationMessage.IsVisible = false;
    }

}
