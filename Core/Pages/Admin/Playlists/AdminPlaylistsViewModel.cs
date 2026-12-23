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

namespace Musify.Native.Core.Pages.Admin.Playlists
{
    public sealed partial class AdminPlaylistsViewModel(
        IMusifyApi api,
        SessionState session,
        BackgroundWork background,
        TimeProvider time,
        IErrorReporter errors,
        IAdminCatalogActions actions,
        AdminEditorFactory editors)
        : AdminCatalogViewModel<AdminPlaylistRow, AdminPlaylistEditorViewModel>(
            session,
            background,
            time,
            errors,
            "Load administration playlists")
    {
        [RelayCommand]
        Task OpenAsync(AdminPlaylistRow? row, CancellationToken cancellationToken) =>
            row == null ? Task.CompletedTask : actions.OpenPlaylistAsync(row.Playlist.Id, cancellationToken);

        protected override AdminPlaylistEditorViewModel CreateEditor(AdminPlaylistRow row) =>
            new AdminPlaylistEditorViewModel(
                row,
                editors.CreateUserPicker(AdminUserSelection.One),
                editors.CreateCollectionSongs(AdminCollectionKind.Playlist, row.Playlist.Id));

        protected override Func<CancellationToken, Task> PrepareSave(AdminPlaylistEditorViewModel editor)
        {
            var request = editor.ToRequest();
            var removedIds = editor.RemovedCoAuthorIds.ToArray();

            return async token =>
            {
                var playlistId = editor.Playlist.Playlist.Id;
                foreach (var userId in removedIds)
                {
                    await api.Admin.RemovePlaylistCoAuthorAsync(
                        playlistId,
                        userId,
                        new AdminDeletionRequest(request.Reason),
                        token);
                }

                var changed = await api.Admin.ChangePlaylistAsync(playlistId, request, token);
                ReplaceItem(editor.Playlist, CreateRow(changed));
            };
        }

        protected override AdminDeletionViewModel CreateDeletion(AdminPlaylistRow row) =>
            new AdminDeletionViewModel(row.Name, UiText.PlaylistLowercase);

        protected override Task DeleteAsync(
            AdminPlaylistRow row,
            AdminDeletionRequest request,
            CancellationToken cancellationToken) =>
            api.Admin.DeletePlaylistAsync(row.Playlist.Id, request, cancellationToken);

        protected override async Task<AdminRowPage<AdminPlaylistRow>> ReadPageAsync(
            int pageNumber,
            CancellationToken cancellationToken)
        {
            var page = await api.Admin.GetPlaylistsAsync(Search, pageNumber, PageSize, cancellationToken);
            var rows = page.Items.Select(CreateRow).ToArray();
            return new AdminRowPage<AdminPlaylistRow>(rows, page.HasNextPage);
        }

        AdminPlaylistRow CreateRow(AdminPlaylist playlist) =>
            new AdminPlaylistRow(
                playlist,
                CoverSource.Versioned(
                    size => api.Playlists.GetPlaylistCoverUri(playlist.Id, size),
                    playlist.UpdatedAt,
                    imageKey: null));
    }
}
