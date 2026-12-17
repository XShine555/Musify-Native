using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Pages.Admin.Editing;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Admin.Users;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Admin.Songs
{
    public sealed partial class AdminSongsViewModel : AdminListViewModel<AdminSongRow>, IAdminDeletionHost
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly TimeProvider _time;

        readonly IAdminCatalogActions _actions;

        AdminTrackPublicationStatus? _status;

        AdminSongRow? _deletedRow;

        public AdminSongsViewModel(
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            TimeProvider time,
            IErrorReporter errors,
            IAdminCatalogActions actions)
            : base(session, background, time, errors, "Load administration songs")
        {
            _api = api;
            _session = session;
            _background = background;
            _time = time;
            _actions = actions;
            Owner = new AdminUserPickerViewModel(api, session, background, time, AdminUserSelection.Many);
            Owner.SelectionChanged += (_, _) => ReloadForNewQuery();
            Genre = new GenreFilterViewModel();
            Genre.SelectionChanged += (_, _) => ReloadForNewQuery();
            StatusOptions = BuildStatusOptions();
            Action = new AdminActionState(session, errors);
        }

        public AdminUserPickerViewModel Owner { get; }

        public AdminActionState Action { get; }

        [ObservableProperty]
        public partial AdminDeletionViewModel? Deletion { get; private set; }

        public GenreFilterViewModel Genre { get; }

        [ObservableProperty]
        public partial IReadOnlyList<DropdownOption> StatusOptions { get; private set; }

        public string StatusDisplayText => _status switch
        {
            AdminTrackPublicationStatus.Published => UiText.Published,
            AdminTrackPublicationStatus.Draft => UiText.Draft,
            _ => UiText.AllStatuses
        };

        [ObservableProperty]
        public partial AdminSongEditorViewModel? Editor { get; private set; }

        partial void OnEditorChanged(AdminSongEditorViewModel? oldValue, AdminSongEditorViewModel? newValue)
        {
            oldValue?.Close();
            newValue?.Open();
        }

        [RelayCommand]
        void ChooseStatus(DropdownOption? option)
        {
            if (option == null || !option.IsEnabled)
                return;

            AdminTrackPublicationStatus? status = option.Value == null
                ? null
                : Enum.Parse<AdminTrackPublicationStatus>(option.Value);
            if (status == _status)
                return;

            _status = status;
            StatusOptions = BuildStatusOptions();
            OnPropertyChanged(nameof(StatusDisplayText));
            ReloadForNewQuery();
        }

        [RelayCommand]
        void Edit(AdminSongRow? row)
        {
            if (row == null)
                return;

            var editor = new AdminSongEditorViewModel(
                row,
                new AdminUserPickerViewModel(_api, _session, _background, _time, AdminUserSelection.One),
                new AdminContributorPickerViewModel(_api, _session, _background, _time, row.Track));
            Editor = editor;
            _background.Run(token => LoadGenreOptionsAsync(editor, token), "Load administration song genres");
        }

        async Task LoadGenreOptionsAsync(AdminSongEditorViewModel editor, CancellationToken cancellationToken)
        {
            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);
            try
            {
                var genres = await _api.Tracks.GetAvailableGenresAsync(lease.Token);
                if (lease.IsCurrent && ReferenceEquals(Editor, editor))
                    editor.GenreOptions = genres;
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                // The editor belongs to another account now.
            }
        }

        [RelayCommand]
        void CloseEditor() => Editor = null;

        [RelayCommand]
        Task SaveAsync(CancellationToken cancellationToken)
        {
            var editor = Editor;
            if (editor == null || !editor.CanSave)
                return Task.CompletedTask;

            var request = editor.ToRequest();
            var removedIds = editor.Contributors.RemovedCoAuthorIds.ToArray();
            var invitedIds = editor.Contributors.InvitedUserIds;
            var isSaved = false;
            return Action.RunAsync(
                async token =>
                {
                    // A retry after a failed invitation must not save the song twice.
                    if (!isSaved)
                    {
                        // Co-authors go first, so the saved song comes back without them.
                        foreach (var userId in removedIds)
                        {
                            await _api.Admin.RemoveTrackCoAuthorAsync(
                                editor.Song.Id,
                                userId,
                                new AdminDeletionRequest(request.Reason),
                                token);
                        }

                        var changed = await _api.Admin.ChangeTrackAsync(editor.Song.Id, request, token);
                        ReplaceItem(editor.Song, CreateRow(changed));
                        isSaved = true;
                    }

                    if (invitedIds.Count > 0)
                        await InviteCoAuthorsAsync(editor.Song.Id, invitedIds, token);

                    if (ReferenceEquals(Editor, editor))
                        Editor = null;
                },
                cancellationToken);
        }

        async Task InviteCoAuthorsAsync(Guid trackId, IReadOnlyList<string> userIds, CancellationToken cancellationToken)
        {
            var members = await _api.CoAuthors.GetMembersAsync(CoAuthorResource.Track, trackId, cancellationToken);
            foreach (var userId in userIds.Where(id => !members.Any(member => member.UserId == id)))
                await _api.CoAuthors.InviteAsync(CoAuthorResource.Track, trackId, userId, cancellationToken);
        }

        [RelayCommand]
        void RequestDelete(AdminSongRow? row)
        {
            if (row == null)
                return;

            _deletedRow = row;
            Deletion = new AdminDeletionViewModel(row.Title, UiText.SongLowercase);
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
                    await _api.Admin.DeleteTrackAsync(row.Id, request, token);
                    RemoveItem(row);
                    if (ReferenceEquals(Deletion, deletion))
                        CancelDelete();
                },
                cancellationToken);
        }

        [RelayCommand]
        Task PlayAsync(AdminSongRow? row, CancellationToken cancellationToken) =>
            row == null || !row.IsPublished ? Task.CompletedTask : _actions.PlaySongAsync(row.Track, cancellationToken);

        protected override void OnActivated()
        {
            Owner.Reset();
            Owner.Activate();
            Genre.Reset();
            _status = null;
            StatusOptions = BuildStatusOptions();
            OnPropertyChanged(nameof(StatusDisplayText));
            _background.Run(LoadGenresAsync, "Load administration genres");
        }

        protected override void OnDeactivated()
        {
            Owner.Deactivate();
            Editor = null;
            CancelDelete();
        }

        protected override async Task<AdminRowPage<AdminSongRow>> ReadPageAsync(
            int pageNumber,
            CancellationToken cancellationToken)
        {
            var query = new AdminTrackQuery(
                Search,
                Owner.SelectedUsers.Select(user => user.UserId).ToArray(),
                Genre.Selected,
                _status,
                pageNumber,
                PageSize);
            var page = await _api.Admin.GetTracksAsync(query, cancellationToken);
            var rows = page.Items.Select(CreateRow).ToArray();
            return new AdminRowPage<AdminSongRow>(rows, page.HasNextPage);
        }

        AdminSongRow CreateRow(AdminTrack track) =>
            new AdminSongRow(
                track,
                AdminCoverSources.Create(size => _api.Tracks.GetTrackCoverUri(track.Id, size), track.UpdatedAt));

        // The genre menu lists every genre the API accepts, so it can filter songs of any account.
        async Task LoadGenresAsync(CancellationToken cancellationToken)
        {
            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.User?.IsAdministrator != true)
                return;

            var genres = await _api.Tracks.GetAvailableGenresAsync(lease.Token);
            lease.ThrowIfStale();
            Genre.SetGenres(genres.Select(genre => genre.Genre));
        }

        IReadOnlyList<DropdownOption> BuildStatusOptions() =>
        [
            new DropdownOption(Value: null, UiText.AllStatuses, IsEnabled: true, IsSelected: !_status.HasValue),
            StatusOption(AdminTrackPublicationStatus.Published, UiText.Published),
            StatusOption(AdminTrackPublicationStatus.Draft, UiText.Draft)
        ];

        DropdownOption StatusOption(AdminTrackPublicationStatus status, string label) =>
            new DropdownOption(status.ToString(), label, IsEnabled: true, IsSelected: _status == status);
    }
}
