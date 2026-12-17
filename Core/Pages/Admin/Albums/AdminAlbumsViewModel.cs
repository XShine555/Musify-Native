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
        : AdminListViewModel<AdminAlbumRow>(session, background, time, errors, "Load administration albums"),
            IAdminDeletionHost
    {
        AdminAlbumRow? _deletedRow;

        [ObservableProperty]
        public partial AdminAlbumEditorViewModel? Editor { get; private set; }

        public AdminActionState Action { get; } = new AdminActionState(session, errors);

        [ObservableProperty]
        public partial AdminDeletionViewModel? Deletion { get; private set; }

        [RelayCommand]
        void Edit(AdminAlbumRow? row)
        {
            if (row == null)
                return;

            CloseEditor();
            var editor = new AdminAlbumEditorViewModel(
                row,
                editors.CreateOwnerPicker(AdminUserSelection.One),
                editors.CreateCollectionSongs(AdminCollectionKind.Album, row.Album.Id));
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
                    var changed = await api.Admin.ChangeAlbumAsync(editor.Album.Album.Id, request, token);
                    ReplaceItem(editor.Album, CreateRow(changed));
                    if (ReferenceEquals(Editor, editor))
                        CloseEditor();
                },
                cancellationToken);
        }

        [RelayCommand]
        void RequestDelete(AdminAlbumRow? row)
        {
            if (row == null)
                return;

            _deletedRow = row;
            Deletion = new AdminDeletionViewModel(row.Title, UiText.AlbumLowercase);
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
                    await api.Admin.DeleteAlbumAsync(row.Album.Id, request, token);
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
        Task OpenAsync(AdminAlbumRow? row, CancellationToken cancellationToken) =>
            row == null ? Task.CompletedTask : actions.OpenAlbumAsync(row.Album.Id, cancellationToken);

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
                AdminCoverSources.Create(size => api.Albums.GetAlbumCoverUri(album.Id, size), album.UpdatedAt));
    }
}
