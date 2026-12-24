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
    public sealed partial class AdminSongsViewModel : AdminCatalogViewModel<AdminSongRow, AdminSongEditorViewModel>
    {
        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly IAdminCatalogActions _actions;

        readonly AdminEditorFactory _editors;

        AdminTrackPublicationStatus? _status;

        public AdminSongsViewModel(
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            TimeProvider time,
            IErrorReporter errors,
            IAdminCatalogActions actions,
            AdminEditorFactory editors)
            : base(session, background, time, errors, "Load administration songs")
        {
            _api = api;
            _session = session;
            _background = background;
            _actions = actions;
            _editors = editors;
            Owner = editors.CreateUserPicker(AdminUserSelection.Many);
            Owner.SelectionChanged += (_, _) => ReloadForNewQuery();
            Genre = new GenreFilterViewModel();
            Genre.SelectionChanged += (_, _) => ReloadForNewQuery();
            StatusOptions = BuildStatusOptions();
        }

        public AdminUserPickerViewModel Owner { get; }

        public GenreFilterViewModel Genre { get; }

        [ObservableProperty]
        public partial IReadOnlyList<DropdownOption> StatusOptions { get; private set; }

        public string StatusDisplayText => _status switch
        {
            AdminTrackPublicationStatus.Published => UiText.Published,
            AdminTrackPublicationStatus.Draft => UiText.Draft,
            _ => UiText.AllStatuses
        };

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

        async Task LoadGenreOptionsAsync(AdminSongEditorViewModel editor, CancellationToken cancellationToken)
        {
            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);
            try
            {
                var genres = await _api.Tracks.GetAvailableGenresAsync(lease.Token);
                if (lease.IsCurrent && ReferenceEquals(Editor, editor))
                    editor.GenreSelection.SetOptions(genres);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
            }
        }

        async Task ChangeSongAsync(
            AdminSongRow song,
            AdminChangeTrackRequest request,
            IReadOnlyList<string> removedCoAuthorIds,
            CancellationToken cancellationToken)
        {
            foreach (var userId in removedCoAuthorIds)
            {
                await _api.Admin.RemoveTrackCoAuthorAsync(
                    song.Id,
                    userId,
                    new AdminDeletionRequest(request.Reason),
                    cancellationToken);
            }

            var changed = await _api.Admin.ChangeTrackAsync(song.Id, request, cancellationToken);
            ReplaceItem(song, CreateRow(changed));
        }

        async Task InviteCoAuthorsAsync(Guid trackId, IReadOnlyList<string> userIds, CancellationToken cancellationToken)
        {
            var members = await _api.CoAuthors.GetMembersAsync(CoAuthorResource.Track, trackId, cancellationToken);
            foreach (var userId in userIds.Where(id => !members.Any(member => member.UserId == id)))
                await _api.CoAuthors.InviteAsync(CoAuthorResource.Track, trackId, userId, cancellationToken);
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

        protected override AdminSongEditorViewModel CreateEditor(AdminSongRow row) =>
            new AdminSongEditorViewModel(
                row,
                _editors.CreateUserPicker(AdminUserSelection.One),
                _editors.CreateContributorPicker(row.Track));

        protected override void OnEditorOpened(AdminSongEditorViewModel editor) =>
            _background.Run(token => LoadGenreOptionsAsync(editor, token), "Load administration song genres");

        protected override Func<CancellationToken, Task> PrepareSave(AdminSongEditorViewModel editor)
        {
            var request = editor.ToRequest();
            var removedIds = editor.Contributors.RemovedCoAuthorIds.ToArray();
            var invitedIds = editor.Contributors.InvitedUserIds;
            var isSaved = false;

            return async token =>
            {
                if (!isSaved)
                {
                    await ChangeSongAsync(editor.Song, request, removedIds, token);
                    isSaved = true;
                }

                if (invitedIds.Count > 0)
                    await InviteCoAuthorsAsync(editor.Song.Id, invitedIds, token);
            };
        }

        protected override AdminDeletionViewModel CreateDeletion(AdminSongRow row) =>
            new AdminDeletionViewModel(row.Title, UiText.SongLowercase);

        protected override Task DeleteAsync(
            AdminSongRow row,
            AdminDeletionRequest request,
            CancellationToken cancellationToken) =>
            _api.Admin.DeleteTrackAsync(row.Id, request, cancellationToken);

        protected override void OnDeactivated()
        {
            base.OnDeactivated();
            Owner.Deactivate();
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
                CoverSource.Versioned(
                    size => _api.Tracks.GetTrackCoverUri(track.Id, size),
                    track.UpdatedAt,
                    imageKey: null));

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
