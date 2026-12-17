using Avalonia.Controls;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Pages.Admin.Fields;

namespace Musify.Native.Pages.Admin.Playlists
{
    public partial class AdminPlaylistEditorDialog : UserControl
    {
        public AdminPlaylistEditorDialog(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            InitializeComponent();
            AdminCoverController.Attach(CoverField, filePicker, background, errors, ImagePickerPurpose.PlaylistCover);
        }
    }
}
