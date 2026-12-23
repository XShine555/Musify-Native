using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Admin.Users;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Albums
{
    public sealed partial class AdminAlbumsViewModel(
        IMusifyApi api,
        SessionState session,
        BackgroundWork background,
        TimeProvider time,
        IErrorReporter errors,
        IAdminCatalogActions actions,
        AdminEditorFactory editors)
        : AdminCatalogViewModel<AdminAlbumRow, AdminAlbumEditorViewModel>(
            session,
            background,
            time,
            errors,
            "Load administration albums")
    {
        [RelayCommand]
        Task OpenAsync(AdminAlbumRow? row, CancellationToken cancellationToken) =>
            row == null ? Task.CompletedTask : actions.OpenAlbumAsync(row.Album.Id, cancellationToken);

        protected override AdminAlbumEditorViewModel CreateEditor(AdminAlbumRow row) =>
            new AdminAlbumEditorViewModel(
                row,
                editors.CreateUserPicker(AdminUserSelection.One),
                editors.CreateCollectionSongs(AdminCollectionKind.Album, row.Album.Id));

        protected override Func<CancellationToken, Task> PrepareSave(AdminAlbumEditorViewModel editor)
        {
            var request = editor.ToRequest();

            return async token =>
            {
                var changed = await api.Admin.ChangeAlbumAsync(editor.Album.Album.Id, request, token);
                ReplaceItem(editor.Album, CreateRow(changed));
            };
        }

        protected override AdminDeletionViewModel CreateDeletion(AdminAlbumRow row) =>
            new AdminDeletionViewModel(row.Title, UiText.AlbumLowercase);

        protected override Task DeleteAsync(
            AdminAlbumRow row,
            AdminDeletionRequest request,
            CancellationToken cancellationToken) =>
            api.Admin.DeleteAlbumAsync(row.Album.Id, request, cancellationToken);

        protected override async Task<AdminRowPage<AdminAlbumRow>> ReadPageAsync(
            int pageNumber,
            CancellationToken cancellationToken)
        {
            var page = await api.Admin.GetAlbumsAsync(Search, pageNumber, PageSize, cancellationToken);
            var rows = page.Items.Select(CreateRow).ToArray();
            return new AdminRowPage<AdminAlbumRow>(rows, page.HasNextPage);
        }

        AdminAlbumRow CreateRow(AdminAlbum album) =>
            new AdminAlbumRow(
                album,
                CoverSource.Versioned(
                    size => api.Albums.GetAlbumCoverUri(album.Id, size),
                    album.UpdatedAt,
                    imageKey: null));
    }
}
