using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.ViewModels;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Editors
{
    public partial class AlbumEditorPage : View<LibraryViewModel>, ICoverPickerTarget
    {
        readonly CoverPicker _cover;

        readonly BackgroundWork _background;

        CancellationTokenSource? _tracksRequest;

        public AlbumEditorPage(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            _background = background;
            _cover = CoverPicker.Create(this, filePicker, background, errors, ImagePickerPurpose.AlbumCover);
            InitializeComponent();
            AttachedToVisualTree += (_, _) => _background.Run(LoadTracksAsync, "Load album editor tracks");

            DetachedFromVisualTree += (_, _) =>
            {
                _tracksRequest?.Cancel();
                _cover.Clear();
            };
        }

        async Task LoadTracksAsync(CancellationToken cancellationToken)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
                return;

            using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _tracksRequest = request;
            try
            {
                await viewModel.LoadAllOwnedTracksAsync(request.Token);
            }
            finally
            {
                if (ReferenceEquals(_tracksRequest, request))
                    _tracksRequest = null;
            }
        }

        void OnAddSongClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is TrackViewModel track && ViewModel != null)
                ViewModel.Editor.Album.AddSong(track);
        }

        void OnRemoveSongClicked(object? sender, RoutedEventArgs eventArgs)
        {
            if (sender is Button button && button.Tag is TrackViewModel track && ViewModel != null)
                ViewModel.Editor.Album.RemoveSong(track);
        }

        void OnChooseCoverClicked(object? sender, RoutedEventArgs eventArgs) => _cover.Choose();

        void ICoverPickerTarget.ShowCover(PickedCover cover)
        {
            DesktopCoverPreview.Source = MobileCoverPreview.Source = cover.Preview;
            ViewModel?.Editor.Album.SetCover(cover.Asset);
        }

        void ICoverPickerTarget.ClearCover() => DesktopCoverPreview.Source = MobileCoverPreview.Source = null;

        void ICoverPickerTarget.ShowCoverError(string message) => ViewModel?.Editor.Album.ShowValidation(message);
    }
}
