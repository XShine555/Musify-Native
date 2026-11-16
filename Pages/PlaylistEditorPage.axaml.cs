using Avalonia.Controls;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Native.Core.Models;
using Native.Core.Services;
using Native.Core.Features.Library;
using Native.Core.ViewModels;

namespace Native.Pages;

public partial class PlaylistEditorPage : UserControl
{
    private UploadAsset? _coverAsset;
    private Bitmap? _preview;
    private CancellationTokenSource? _filePickerCancellation;

    public IFilePickerService? FilePickerService { get; set; }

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
        DetachedFromVisualTree += (_, _) =>
        {
            _filePickerCancellation?.Cancel();
            SelectedCoverPreview.Source = null;
            _preview?.Dispose();
            _preview = null;
        };
        KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.Key == Key.Escape && DataContext is LibraryViewModel { IsLoading: false } viewModel)
            {
                viewModel.Editor.CancelEditorCommand.Execute(null);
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
        var isEditing = DataContext is LibraryViewModel { SelectedCollection.Playlist: not null };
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
        if (FilePickerService is not { } filePicker) return;
        _filePickerCancellation?.Cancel();
        using var pickerCancellation = new CancellationTokenSource();
        _filePickerCancellation = pickerCancellation;
        try
        {
            if (await filePicker.PickImageAsync(ImagePickerPurpose.PlaylistCover, pickerCancellation.Token) is { } selectedAsset &&
                !pickerCancellation.IsCancellationRequested && TopLevel.GetTopLevel(this) is not null)
            {
                await using var stream = await selectedAsset.OpenRead();
                var preview = new Bitmap(stream);
                if (pickerCancellation.IsCancellationRequested || TopLevel.GetTopLevel(this) is null) { preview.Dispose(); return; }
                _coverAsset = selectedAsset;
                SelectedCoverPreview.Source = preview;
                _preview?.Dispose(); _preview = preview;
                ExistingCover.IsVisible = CoverHint.IsVisible = false;
            }
        }
        catch (OperationCanceledException) when (pickerCancellation.IsCancellationRequested) { }
        catch (Exception exception)
        {
            ValidationMessage.Text = $"Unable to open the selected cover image: {exception.Message}";
        }
        finally
        {
            if (ReferenceEquals(_filePickerCancellation, pickerCancellation)) _filePickerCancellation = null;
        }
    }

    private async void OnSaveClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs eventArgs)
    {
        if (DataContext is not LibraryViewModel viewModel || string.IsNullOrWhiteSpace(viewModel.Editor.PlaylistName))
        {
            ValidationMessage.Text = "Enter a playlist name.";
            return;
        }

        if (viewModel.IsLoading) return;

        ValidationMessage.Text = string.Empty;
        var description = string.IsNullOrWhiteSpace(viewModel.Editor.PlaylistDescription)
            ? null
            : viewModel.Editor.PlaylistDescription.Trim();

        try
        {
            if (viewModel.SelectedCollection?.Playlist is { } playlist)
            {
                var request = new PlaylistUpdateRequest(
                    viewModel.Editor.PlaylistName.Trim(), description, null, viewModel.Editor.PlaylistVisibility);
                if (_coverAsset is null)
                {
                    await viewModel.UpdatePlaylistAsync(playlist.Id, request);
                }
                else
                {
                    var (picture, stream) = await OpenCoverAsync(_coverAsset);
                    await using var content = stream;
                    await viewModel.UpdatePlaylistWithCoverAsync(playlist.Id, request, picture, content);
                }

                if (viewModel.HasError) ValidationMessage.Text = viewModel.ErrorMessage;
                return;
            }

            if (_coverAsset is null)
            {
                await viewModel.CreatePlaylistAsync(new PlaylistWriteRequest(
                    viewModel.Editor.PlaylistName.Trim(), description, viewModel.Editor.PlaylistVisibility, null));
                if (viewModel.HasError) ValidationMessage.Text = viewModel.ErrorMessage;
                return;
            }

            var (coverRequest, coverStream) = await OpenCoverAsync(_coverAsset);
            await using var creationContent = coverStream;
            await viewModel.CreatePlaylistWithCoverAsync(
                viewModel.Editor.PlaylistName.Trim(), description, viewModel.Editor.PlaylistVisibility,
                coverRequest, creationContent);
            if (viewModel.HasError) ValidationMessage.Text = viewModel.ErrorMessage;
        }
        catch (Exception exception)
        {
            ValidationMessage.Text = $"Unable to save the playlist: {exception.Message}";
        }
    }

    private static async Task<(PictureUploadRequest Request, Stream Content)> OpenCoverAsync(UploadAsset asset)
    {
        if (asset.SizeBytes <= 0)
        {
            throw new InvalidDataException("The selected cover image has no readable content.");
        }

        var request = new PictureUploadRequest(asset.FileType, asset.ContentType, asset.SizeBytes);
        return (request, await asset.OpenRead());
    }
}
