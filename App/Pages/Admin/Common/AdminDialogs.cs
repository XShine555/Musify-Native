using Musify.Native.Core.Errors;
using Musify.Native.Core.Pages.Admin;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Pages.Admin.Albums;
using Musify.Native.Pages.Admin.Playlists;
using Musify.Native.Pages.Admin.Songs;
using Musify.Native.Shared.Components.Dialogs;

namespace Musify.Native.Pages.Admin.Common
{
    public sealed class AdminDialogs : IDisposable
    {
        readonly List<AdminCatalogDialogs> _catalogs;

        public AdminDialogs(
            AdminViewModel admin,
            IDialogStack dialogs,
            IFilePickerService filePicker,
            BackgroundWork background,
            IErrorReporter errors)
        {
            _catalogs =
            [
                new AdminCatalogDialogs(
                    admin.Songs, dialogs, () => new AdminSongEditorDialog(filePicker, background, errors)),
                new AdminCatalogDialogs(
                    admin.Playlists, dialogs, () => new AdminPlaylistEditorDialog(filePicker, background, errors)),
                new AdminCatalogDialogs(
                    admin.Albums, dialogs, () => new AdminAlbumEditorDialog(filePicker, background, errors))
            ];
        }

        public void Dispose()
        {
            foreach (var catalog in _catalogs)
                catalog.Dispose();
        }
    }
}
