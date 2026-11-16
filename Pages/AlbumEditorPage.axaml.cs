using Avalonia.Controls;
using Avalonia;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class AlbumEditorPage : UserControl
{
    private UploadAsset? _coverAsset;
    private bool _isSaving;
    private bool _choosingSongs;
    private Bitmap? _preview;
    private CancellationTokenSource? _filePickerCancellation;

    public IFilePickerService? FilePickerService { get; set; }

    public AlbumEditorPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        AttachedToVisualTree += (_, _) => UpdateResponsiveLayout();
        SongHeading.SizeChanged += (_, _) => UpdateSongHeading();
        DetachedFromVisualTree += (_, _) =>
        {
            _filePickerCancellation?.Cancel();
            DesktopCoverPreview.Source = MobileCoverPreview.Source = null;
            _preview?.Dispose();
            _preview = null;
        };
    }

    private void UpdateResponsiveLayout()
    {
        var width = this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.Bounds.Width ?? Bounds.Width;
        DesktopEditor.IsVisible = width > 1024;
        MobileEditor.IsVisible = width <= 1024;
    }

    // Mirrors the web's wrapping flex row: the 190 px search sits to the right of the title when both fit,
    // and drops under it (left-aligned) when the panel is narrow.
    private void UpdateSongHeading()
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

    private void SetValidation(string message)
    {
        ValidationMessage.Text = MobileValidationMessage.Text = message;
        ValidationMessage.IsVisible = message.Length > 0;
        MobileValidationMessage.IsVisible = message.Length > 0;
    }

    private void OnSongSearchChanged(object? sender, TextChangedEventArgs eventArgs)
    {
        var query = (sender as TextBox)?.Text?.Trim() ?? string.Empty;
        foreach (var row in this.GetVisualDescendants().OfType<Control>().Where(control => control.Tag is TrackViewModel))
        {
            var track = (TrackViewModel)row.Tag!;
            row.Classes.Set("filtered-out", !track.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !track.ArtistName.Contains(query, StringComparison.OrdinalIgnoreCase));
        }
    }

    private void OnAddSongClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is Button { Tag: TrackViewModel track }) track.IsAlbumTrackSelected = true;
        UpdateSelectionCount();
    }

    private void OnRemoveSongClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (sender is Button { Tag: TrackViewModel track }) track.IsAlbumTrackSelected = false;
        UpdateSelectionCount();
    }

    private void UpdateSelectionCount()
    {
        var count = (DataContext as MusifyViewModel)?.MyTracks.Count(track => track.IsAlbumTrackSelected) ?? 0;
        MobileSongsCount.Text = $"Step 2 of 2 · {count} songs selected.";
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (DataContext is not MusifyViewModel viewModel) return;
        foreach (var track in viewModel.MyTracks) track.IsAlbumTrackSelected = false;
        viewModel.CreateAlbumTitle = string.Empty;
        viewModel.CreateAlbumDescription = string.Empty;
        viewModel.CancelEditorCommand.Execute(null);
    }

    private void OnBackClicked(object? sender, RoutedEventArgs eventArgs) => SetMobileStep(false);

    private void OnMobileSubmitClicked(object? sender, RoutedEventArgs eventArgs)
    {
        if (_choosingSongs) { OnSaveClicked(sender, eventArgs); return; }
        SetMobileStep(true);
    }

    private void SetMobileStep(bool choosingSongs)
    {
        _choosingSongs = choosingSongs;
        MobileDetails.IsVisible = !choosingSongs;
        MobileSongs.IsVisible = choosingSongs;
        MobileBackButton.IsVisible = choosingSongs;
        MobileCancelButton.IsVisible = !choosingSongs;
        MobileHeaderTitle.Text = choosingSongs ? "Choose songs" : "Create album";
        MobileSubmitButton.Content = choosingSongs ? "Create album" : "Choose songs";
        UpdateSelectionCount();
    }

    private async void OnChooseCoverClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (FilePickerService is not { } filePicker) return;
        _filePickerCancellation?.Cancel();
        using var pickerCancellation = new CancellationTokenSource();
        _filePickerCancellation = pickerCancellation;
        try
        {
            if (await filePicker.PickImageAsync(ImagePickerPurpose.AlbumCover, pickerCancellation.Token) is { } selectedAsset &&
                !pickerCancellation.IsCancellationRequested && TopLevel.GetTopLevel(this) is not null)
            {
                await using var stream = await selectedAsset.OpenRead();
                var preview = new Bitmap(stream);
                if (pickerCancellation.IsCancellationRequested || TopLevel.GetTopLevel(this) is null) { preview.Dispose(); return; }
                _coverAsset = selectedAsset;
                DesktopCoverPreview.Source = MobileCoverPreview.Source = preview;
                _preview?.Dispose(); _preview = preview;
                DesktopCoverHint.IsVisible = MobileCoverHint.IsVisible = false;
            }
        }
        catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested) { }
        catch (Exception exception)
        {
            SetValidation($"Unable to open the selected cover image: {exception.Message}");
        }
        finally
        {
            if (ReferenceEquals(_filePickerCancellation, pickerCancellation)) _filePickerCancellation = null;
        }
    }

    private async void OnSaveClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (MobileEditor.IsVisible) ReleaseYearInput.Text = MobileReleaseYearInput.Text;
        if (DataContext is not MusifyViewModel viewModel || string.IsNullOrWhiteSpace(viewModel.CreateAlbumTitle))
        {
            SetValidation("Enter an album title.");
            return;
        }

        if (viewModel.IsLoading || _isSaving) return;

        var coverAsset = _coverAsset;
        if (coverAsset is null)
        {
            SetValidation("Choose a cover image to create an album.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(ReleaseYearInput.Text) &&
            (!int.TryParse(ReleaseYearInput.Text, out var year) || year is < 1900 or > 2100))
        {
            SetValidation("Enter a release year between 1900 and 2100.");
            return;
        }

        int? releaseYear = int.TryParse(ReleaseYearInput.Text, out var parsedYear) ? parsedYear : null;
        SetValidation(string.Empty);
        _isSaving = true;

        try
        {
            if (coverAsset.SizeBytes <= 0)
            {
                SetValidation("The selected cover image has no readable content.");
                return;
            }

            await using var content = await coverAsset.OpenRead();
            await viewModel.CreateAlbumWithCoverAsync(
                viewModel.CreateAlbumTitle.Trim(),
                string.IsNullOrWhiteSpace(viewModel.CreateAlbumDescription) ? null : viewModel.CreateAlbumDescription.Trim(),
                releaseYear,
                new PictureUploadRequest(coverAsset.FileType, coverAsset.ContentType, coverAsset.SizeBytes),
                content);
            if (viewModel.HasError) SetValidation(viewModel.ErrorMessage);
        }
        catch (Exception exception)
        {
            SetValidation($"Unable to create the album: {exception.Message}");
        }
        finally { _isSaving = false; }
    }
}

