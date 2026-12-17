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
        : AdminListViewModel<AdminPlaylistRow>(session, background, time, errors, "Load administration playlists"),
            IAdminDeletionHost
    {
        AdminPlaylistRow? _deletedRow;

        [ObservableProperty]
        public partial AdminPlaylistEditorViewModel? Editor { get; private set; }

        public AdminActionState Action { get; } = new AdminActionState(session, errors);

        [ObservableProperty]
        public partial AdminDeletionViewModel? Deletion { get; private set; }

        [RelayCommand]
        void Edit(AdminPlaylistRow? row)
        {
            if (row == null)
                return;

            CloseEditor();
            var editor = new AdminPlaylistEditorViewModel(
                row,
                editors.CreateOwnerPicker(AdminUserSelection.One),
                editors.CreateCollectionSongs(AdminCollectionKind.Playlist, row.Playlist.Id));
            Editor = editor;
            editor.Open();
        }

        [RelayCommand]
        void CloseEditor()
        {
            Editor?.Close();
            Editor = null;
        }

        [RelayCommand]
        Task SaveAsync(CancellationToken cancellationToken)
        {
            var editor = Editor;
            if (editor == null || !editor.CanSave)
                return Task.CompletedTask;

            var request = editor.ToRequest();
            return Action.RunAsync(
                async token =>
                {
                    // Co-authors go first, so the saved playlist comes back without them.
                    foreach (var userId in editor.RemovedCoAuthorIds)
                    {
                        await api.Admin.RemovePlaylistCoAuthorAsync(
                            editor.Playlist.Playlist.Id,
                            userId,
                            new AdminDeletionRequest(request.Reason),
                            token);
                    }

                    var changed = await api.Admin.ChangePlaylistAsync(editor.Playlist.Playlist.Id, request, token);
                    ReplaceItem(editor.Playlist, CreateRow(changed));
                    if (ReferenceEquals(Editor, editor))
                        CloseEditor();
                },
                cancellationToken);
        }

        [RelayCommand]
        void RequestDelete(AdminPlaylistRow? row)
        {
            if (row == null)
                return;

            _deletedRow = row;
            Deletion = new AdminDeletionViewModel(row.Name, UiText.PlaylistLowercase);
        }

        [RelayCommand]
        void CancelDelete()
        {
            _deletedRow = null;
            Deletion = null;
        }

        [RelayCommand]
        Task ConfirmDeleteAsync(CancellationToken cancellationToken)
        {
            var row = _deletedRow;
            var deletion = Deletion;
            if (row == null || deletion == null || !deletion.HasReason)
                return Task.CompletedTask;

            var request = new AdminDeletionRequest(deletion.Reason.Trim());
            return Action.RunAsync(
                async token =>
                {
                    await api.Admin.DeletePlaylistAsync(row.Playlist.Id, request, token);
                    RemoveItem(row);
                    if (ReferenceEquals(Deletion, deletion))
                        CancelDelete();
                },
                cancellationToken);
        }

        protected override void OnDeactivated()
        {
            CloseEditor();
            CancelDelete();
        }

        [RelayCommand]
        Task OpenAsync(AdminPlaylistRow? row, CancellationToken cancellationToken) =>
            row == null ? Task.CompletedTask : actions.OpenPlaylistAsync(row.Playlist.Id, cancellationToken);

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
                AdminCoverSources.Create(size => api.Playlists.GetPlaylistCoverUri(playlist.Id, size), playlist.UpdatedAt));
    }
}
