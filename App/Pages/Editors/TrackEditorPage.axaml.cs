using Avalonia.Controls;
using Avalonia.Interactivity;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;

namespace Musify.Native.Pages.Editors
{
    public sealed partial class TrackEditorPage : View<TrackEditorViewModel>, ICoverPickerTarget, IDisposable
    {
        readonly CoverPicker _cover;

        public TrackEditorPage(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            _cover = CoverPicker.Create(this, filePicker, background, errors, ImagePickerPurpose.TrackCover);
            InitializeComponent();

            AttachedToVisualTree += (_, _) =>
            {
                ViewModel?.LoadGenresCommand.Execute(null);
                ViewModel?.CoAuthors.LoadCommand.Execute(null);
            };
            DetachedFromVisualTree += (_, _) =>
            {
                _cover.Cancel();
                ViewModel?.LoadGenresCommand.Cancel();
                ViewModel?.CoAuthors.LoadCommand.Cancel();
                ViewModel?.CoAuthors.SearchCommand.Cancel();
            };
        }

        public void Dispose() => _cover.Clear();

        void OnChooseCoverClicked(object? sender, RoutedEventArgs eventArgs) => _cover.Choose();

        void ICoverPickerTarget.ShowCover(PickedCover cover)
        {
            CoverPreview.Source = cover.Preview;
            ViewModel?.SetCover(cover.Asset);
        }

        void ICoverPickerTarget.ClearCover() => CoverPreview.Source = null;

        void ICoverPickerTarget.ShowCoverError(string message) => ViewModel?.ShowValidation(message);
    }
}
