using Avalonia.Controls;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Pages.Admin
{
    public partial class AdminAlbumEditorDialog : UserControl
    {
        public AdminAlbumEditorDialog(IFilePickerService filePickerService, BackgroundWork backgroundTasks)
        {
            InitializeComponent();
            CoverField.FilePickerService = filePickerService;
            CoverField.BackgroundTasks = backgroundTasks;
            CoverField.Purpose = ImagePickerPurpose.AlbumCover;
        }
    }
}
