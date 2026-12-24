using Avalonia.Controls;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Pages.Admin.Songs
{
    public partial class AdminSongEditorDialog : UserControl
    {
        public AdminSongEditorDialog(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            InitializeComponent();
            CoverField.EnableSelection(filePicker, background, errors, ImagePickerPurpose.TrackCover);
        }
    }
}
