using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Library;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Pages.Editors
{
    public partial class PlaylistEditorPage : View<LibraryViewModel>, ICoverPickerTarget
    {
        readonly CoverPicker _cover;

        public PlaylistEditorPage(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            _cover = CoverPicker.Create(this, filePicker, background, errors, ImagePickerPurpose.PlaylistCover);
            InitializeComponent();

            AttachedToVisualTree += (_, _) =>
            {
                FocusInitialElement();
                ViewModel?.Editor.Playlist.CoAuthors.LoadCommand.Execute(null);
            };

            DetachedFromVisualTree += (_, _) =>
            {
                ViewModel?.Editor.Playlist.CoAuthors.LoadCommand.Cancel();
                ViewModel?.Editor.Playlist.CoAuthors.SearchCommand.Cancel();
                _cover.Clear();
            };

            KeyDown += (_, eventArgs) =>
            {
                if (eventArgs.Key == Key.Escape && ViewModel != null && ViewModel.IsLoading == false)
                {
                    ViewModel.Editor.CancelEditorCommand.Execute(null);
                    eventArgs.Handled = true;
                }
            };
        }

        void FocusInitialElement()
        {
            if (ViewportClasses.IsPhone(this))
                DialogSurface.Focus();
            else
                NameInput.Focus();
        }

        void OnChooseCoverClicked(object? sender, RoutedEventArgs eventArgs) => _cover.Choose();

        void ICoverPickerTarget.ShowCover(PickedCover cover)
        {
            SelectedCoverPreview.Source = cover.Preview;
            ViewModel?.Editor.Playlist.SetCover(cover.Asset);
        }

        void ICoverPickerTarget.ClearCover() => SelectedCoverPreview.Source = null;

        void ICoverPickerTarget.ShowCoverError(string message) => ViewModel?.Editor.Playlist.ShowValidation(message);
    }
}
