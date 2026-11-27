using Avalonia.Controls;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;

namespace Musify.Native.Pages.Admin
{
    public partial class AdminPlaylistEditorDialog : UserControl
    {
        public AdminPlaylistEditorDialog(IFilePickerService filePickerService, BackgroundWork backgroundTasks)
        {
            InitializeComponent();
            CoverField.FilePickerService = filePickerService;
            CoverField.BackgroundTasks = backgroundTasks;
            CoverField.Purpose = ImagePickerPurpose.PlaylistCover;
        }
    }
}
