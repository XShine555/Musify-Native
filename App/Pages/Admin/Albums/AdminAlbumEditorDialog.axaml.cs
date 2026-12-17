using Avalonia.Controls;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Pages.Admin.Fields;

namespace Musify.Native.Pages.Admin.Albums
{
    public partial class AdminAlbumEditorDialog : UserControl
    {
        public AdminAlbumEditorDialog(IFilePickerService filePicker, BackgroundWork background, IErrorReporter errors)
        {
            InitializeComponent();
            AdminCoverController.Attach(CoverField, filePicker, background, errors, ImagePickerPurpose.AlbumCover);
        }
    }
}
