using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;
using Musify.Native.Shared.Components.Inputs;

namespace Musify.Native.Pages.Editors
{
    public sealed partial class TrackEditorPage : View<LibraryViewModel>, ICoverPickerTarget, IDisposable
    {
        readonly CoverPicker _cover;

        readonly BackgroundWork _background;

        public TrackEditorPage(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            _background = background;
            _cover = CoverPicker.Create(this, filePicker, background, errors, ImagePickerPurpose.TrackCover);
            InitializeComponent();
            DataContextChanged += (_, _) => InitializeFields();

            AttachedToVisualTree += (_, _) =>
            {
                _background.Run(LoadGenreOptionsAsync, "Load track editor genres");
                ViewModel?.Editor.Track.CoAuthors.LoadCommand.Execute(null);
            };
            DetachedFromVisualTree += (_, _) =>
            {
                _cover.Cancel();
                ViewModel?.Editor.Track.CoAuthors.LoadCommand.Cancel();
                ViewModel?.Editor.Track.CoAuthors.SearchCommand.Cancel();
            };
        }

        async Task LoadGenreOptionsAsync(CancellationToken cancellationToken)
        {
            var library = ViewModel;
            if (library == null)
                return;

            await library.LoadAvailableGenresAsync(cancellationToken);
            SongGenres.SetOptions(library.AvailableGenres);
        }

        public void Dispose() => _cover.Clear();

        void OnChooseCoverClicked(object? sender, RoutedEventArgs eventArgs) => _cover.Choose();

        void ICoverPickerTarget.ShowCover(PickedCover cover)
        {
            CoverPreview.Source = cover.Preview;
            ViewModel?.Editor.Track.SetCover(cover.Asset);
        }

        void ICoverPickerTarget.ClearCover() => CoverPreview.Source = null;

        void ICoverPickerTarget.ShowCoverError(string message) => ViewModel?.Editor.Track.ShowValidation(message);

        void InitializeFields()
        {
            var viewModel = ViewModel;
            if (viewModel == null || viewModel.Editor.SelectedTrack == null)
                return;

            var editor = viewModel.Editor.Track;
            SongGenres.SetSelected(editor.Tags);
            _cover.Clear();
        }

        void OnGenresChanged(object? sender, EventArgs eventArgs)
        {
            if (sender is GenrePicker picker && ViewModel != null)
                ViewModel.Editor.Track.Tags = picker.SelectedGenres;
        }
    }
}
