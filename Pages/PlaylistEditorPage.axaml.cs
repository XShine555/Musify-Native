using Avalonia.Controls;
using Avalonia;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Native.Core.Models;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class PlaylistEditorPage : UserControl
{
    private IStorageFile? _coverFile;
    private Bitmap? _preview;

    public PlaylistEditorPage()
    {
        InitializeComponent();
        ValidationMessage.PropertyChanged += (_, eventArgs) =>
        {
            if (eventArgs.Property == TextBlock.TextProperty) ValidationMessage.IsVisible = !string.IsNullOrWhiteSpace(ValidationMessage.Text);
        };
        DataContextChanged += (_, _) => UpdateEditorMode();
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        AttachedToVisualTree += (_, _) => { UpdateResponsiveLayout(); NameInput.Focus(); };
        DetachedFromVisualTree += (_, _) => { SelectedCoverPreview.Source = null; _preview?.Dispose(); _preview = null; };
        KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.Key == Key.Escape && DataContext is MusifyViewModel { IsLoading: false } viewModel)
            {
                viewModel.CancelEditorCommand.Execute(null);
                eventArgs.Handled = true;
            }
        };
    }

    private void UpdateResponsiveLayout()
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0) return;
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

    private void UpdateEditorMode()
    {
        var isEditing = DataContext is MusifyViewModel { SelectedCollection.Playlist: not null };
        EditorTitle.Text = isEditing ? "Edit playlist" : "Create playlist";
        EditorSubtitle.Text = "Add a cover and your playlist details.";
        SaveButton.Content = isEditing ? "Save changes" : "Create playlist";
        ExistingCover.IsVisible = isEditing;
        CoverHint.IsVisible = !isEditing;
        ChooseCoverButton.IsVisible = true;
        CoverFileName.Text = "Add cover";
    }

    private async void OnChooseCoverClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        try
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage is null) return;

            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose a playlist cover",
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
                SelectedCoverPreview.Source = preview;
                _preview?.Dispose(); _preview = preview;
                ExistingCover.IsVisible = CoverHint.IsVisible = false;
            }
        }
        catch (Exception exception)
        {
            ValidationMessage.Text = $"Unable to open the selected cover image: {exception.Message}";
        }
    }

    private async void OnSaveClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (DataContext is not MusifyViewModel viewModel || string.IsNullOrWhiteSpace(viewModel.CreatePlaylistName))
        {
            ValidationMessage.Text = "Enter a playlist name.";
            return;
        }

        if (viewModel.IsLoading) return;

        ValidationMessage.Text = string.Empty;
        var description = string.IsNullOrWhiteSpace(viewModel.CreatePlaylistDescription)
            ? null
            : viewModel.CreatePlaylistDescription.Trim();

        try
        {
            if (viewModel.SelectedCollection?.Playlist is { } playlist)
            {
                var request = new PlaylistUpdateRequest(
                    viewModel.CreatePlaylistName.Trim(), description, null, viewModel.CreatePlaylistVisibility);
                if (_coverFile is null)
                {
                    await viewModel.UpdatePlaylistAsync(playlist.Id, request);
                }
                else
                {
                    var (picture, stream) = await OpenCoverAsync(_coverFile);
                    await using var content = stream;
                    await viewModel.UpdatePlaylistWithCoverAsync(playlist.Id, request, picture, content);
                }

                if (viewModel.HasError) ValidationMessage.Text = viewModel.ErrorMessage;
                return;
            }

            if (_coverFile is null)
            {
                await viewModel.CreatePlaylistAsync(new PlaylistWriteRequest(
                    viewModel.CreatePlaylistName.Trim(), description, viewModel.CreatePlaylistVisibility, null));
                if (viewModel.HasError) ValidationMessage.Text = viewModel.ErrorMessage;
                return;
            }

            var (coverRequest, coverStream) = await OpenCoverAsync(_coverFile);
            await using var creationContent = coverStream;
            await viewModel.CreatePlaylistWithCoverAsync(
                viewModel.CreatePlaylistName.Trim(), description, viewModel.CreatePlaylistVisibility,
                coverRequest, creationContent);
            if (viewModel.HasError) ValidationMessage.Text = viewModel.ErrorMessage;
        }
        catch (Exception exception)
        {
            ValidationMessage.Text = $"Unable to save the playlist: {exception.Message}";
        }
    }

    private static async Task<(PictureUploadRequest Request, Stream Content)> OpenCoverAsync(IStorageFile file)
    {
        var sizeBytes = Convert.ToInt64((await file.GetBasicPropertiesAsync()).Size);
        if (sizeBytes <= 0)
        {
            throw new InvalidDataException("The selected cover image has no readable content.");
        }

        var extension = Path.GetExtension(file.Name).TrimStart('.').ToLowerInvariant();
        var request = new PictureUploadRequest(extension, GetContentType(extension), sizeBytes);
        return (request, await file.OpenReadAsync());
    }

    private static string GetContentType(string extension) => extension switch
    {
        "jpg" or "jpeg" => "image/jpeg",
        "png" => "image/png",
        "webp" => "image/webp",
        _ => "application/octet-stream"
    };
}
