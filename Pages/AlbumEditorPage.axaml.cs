using Avalonia.Controls;
using Avalonia;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Media.Imaging;
using Native.Core.Models;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class AlbumEditorPage : UserControl
{
    private IStorageFile? _coverFile;
    private bool _isSaving;
    private bool _choosingSongs;
    private Bitmap? _preview;

    public AlbumEditorPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        AttachedToVisualTree += (_, _) => UpdateResponsiveLayout();
        SongHeading.SizeChanged += (_, _) => UpdateSongHeading();
        DetachedFromVisualTree += (_, _) => { DesktopCoverPreview.Source = MobileCoverPreview.Source = null; _preview?.Dispose(); _preview = null; };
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
        try
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage is null) return;

            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose an album cover",
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Image files") { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"] }]
            });

            if (files.FirstOrDefault() is { } selectedFile && TopLevel.GetTopLevel(this) is not null)
            {
                var size = (await selectedFile.GetBasicPropertiesAsync()).Size;
                if (size is null or 0 || size > 10 * 1024 * 1024) throw new InvalidOperationException("Choose a cover smaller than 10 MB with readable content.");
                await using var stream = await selectedFile.OpenReadAsync();
                var preview = new Bitmap(stream);
                if (TopLevel.GetTopLevel(this) is null) { preview.Dispose(); return; }
                _coverFile = selectedFile;
                DesktopCoverPreview.Source = MobileCoverPreview.Source = preview;
                _preview?.Dispose(); _preview = preview;
                DesktopCoverHint.IsVisible = MobileCoverHint.IsVisible = false;
            }
        }
        catch (Exception exception)
        {
            SetValidation($"Unable to open the selected cover image: {exception.Message}");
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

        if (_coverFile is null)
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
            var coverSize = Convert.ToInt64((await _coverFile.GetBasicPropertiesAsync()).Size);
            if (coverSize <= 0)
            {
                SetValidation("The selected cover image has no readable content.");
                return;
            }

            await using var content = await _coverFile.OpenReadAsync();
            var extension = Path.GetExtension(_coverFile.Name).TrimStart('.').ToLowerInvariant();
            await viewModel.CreateAlbumWithCoverAsync(
                viewModel.CreateAlbumTitle.Trim(),
                string.IsNullOrWhiteSpace(viewModel.CreateAlbumDescription) ? null : viewModel.CreateAlbumDescription.Trim(),
                releaseYear,
                new PictureUploadRequest(extension, GetContentType(extension), coverSize),
                content);
            if (viewModel.HasError) SetValidation(viewModel.ErrorMessage);
        }
        catch (Exception exception)
        {
            SetValidation($"Unable to create the album: {exception.Message}");
        }
        finally { _isSaving = false; }
    }

    private static string GetContentType(string extension) => extension switch
    {
        "jpg" or "jpeg" => "image/jpeg",
        "png" => "image/png",
        "webp" => "image/webp",
        _ => "application/octet-stream"
    };
}

