using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Editors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Services.Artwork;
using Musify.Native.Shared;
using Musify.Native.Shared.Behaviors;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Pages.Editors
{
    public partial class PlaylistEditorPage : View<PlaylistEditorViewModel>, ICoverPickerTarget
    {
        readonly CoverPicker _cover;

        public PlaylistEditorPage(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            _cover = CoverPicker.Create(this, filePicker, background, errors, ImagePickerPurpose.PlaylistCover);
            InitializeComponent();

            AttachedToVisualTree += (_, _) =>
            {
                FocusInitialElement();
                ViewModel?.CoAuthors.LoadCommand.Execute(null);
            };

            DetachedFromVisualTree += (_, _) =>
            {
                ViewModel?.CoAuthors.LoadCommand.Cancel();
                ViewModel?.CoAuthors.SearchCommand.Cancel();
                _cover.Clear();
            };

            KeyDown += (_, eventArgs) =>
            {
                if (eventArgs.Key == Key.Escape && ViewModel != null && ViewModel.IsLoading == false)
                {
                    ViewModel.CancelCommand.Execute(null);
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
            ViewModel?.SetCover(cover.Asset);
        }

        void ICoverPickerTarget.ClearCover() => SelectedCoverPreview.Source = null;

        void ICoverPickerTarget.ShowCoverError(string message) => ViewModel?.ShowValidation(message);
    }
}
