using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Admin;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Pages.Admin.Users;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Admin.Editing
{
    // The co-authors of the administration song editor, as in the WebApp: any administrator can take one off, and only
    // the song owner can invite new ones. Choices stay local until the song is saved.
    public sealed partial class AdminContributorPickerViewModel : ObservableObject
    {
        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(250);

        static readonly CompositeFormat _restore = CompositeFormat.Parse(UiText.RestoreContributorFormat);

        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly TimeProvider _time;

        readonly AdminTrack _track;

        readonly List<string> _removedCoAuthorIds = [];

        readonly List<AdminUserOption> _invited = [];

        IReadOnlyList<AdminUserOption> _results = [];

        HashSet<string>? _memberIds;

        AdminLoadState _loadState = AdminLoadState.Loading;

        CancellationTokenSource? _request;

        string? _viewerId;

        string _searchText = string.Empty;

        bool _isActive;

        public AdminContributorPickerViewModel(
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            TimeProvider time,
            AdminTrack track)
        {
            _api = api;
            _session = session;
            _background = background;
            _time = time;
            _track = track;
            Tags = BuildTags();
            Options = BuildOptions();
        }

        [ObservableProperty]
        public partial IReadOnlyList<AdminTag> Tags { get; private set; }

        [ObservableProperty]
        public partial IReadOnlyList<DropdownOption> Options { get; private set; }

        public IReadOnlyList<string> RemovedCoAuthorIds => _removedCoAuthorIds;

        public IReadOnlyList<string> InvitedUserIds => _invited.Select(user => user.UserId).ToArray();

        public bool CanInvite => _viewerId == _track.OwnerUserId;

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (!SetProperty(ref _searchText, value ?? string.Empty))
                    return;

                Options = BuildOptions();
                ScheduleSearch(debounce: true);
            }
        }

        public void Open()
        {
            // The lease only reads the current account to pick the search scope; nothing runs under it.
            using var lease = _session.Capture(AuthRequirement.Optional, CancellationToken.None);
            _viewerId = lease.User?.Id;
            _isActive = true;
            Options = BuildOptions();
            ScheduleSearch(debounce: false);
        }

        public void Close()
        {
            _isActive = false;
            _request?.Cancel();
            _request = null;
        }

        // Taking off an invitation that was not saved yet just drops it.
        [RelayCommand]
        void Remove(string? userId)
        {
            if (userId == null)
                return;

            if (_invited.RemoveAll(user => user.UserId == userId) == 0)
            {
                if (_removedCoAuthorIds.Contains(userId)
                    || !_track.CoAuthors.Any(coAuthor => coAuthor.UserId == userId))
                {
                    return;
                }

                _removedCoAuthorIds.Add(userId);
            }

            Refresh();
        }

        [RelayCommand]
        void Choose(DropdownOption? option)
        {
            if (option == null || !option.IsEnabled || option.Value == null)
                return;

            if (!_removedCoAuthorIds.Remove(option.Value))
            {
                var user = _results.FirstOrDefault(candidate => candidate.UserId == option.Value);
                if (user == null || !CanInvite)
                    return;

                _invited.Add(user);
            }

            SearchText = string.Empty;
            Refresh();
        }

        void Refresh()
        {
            Tags = BuildTags();
            Options = BuildOptions();
        }

        void ScheduleSearch(bool debounce)
        {
            if (_isActive && CanInvite)
                _background.Run(token => SearchAsync(debounce, token), "Search administration contributors");
        }

        async Task SearchAsync(bool debounce, CancellationToken cancellationToken)
        {
            _request?.Cancel();
            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.User?.IsAdministrator != true)
                return;

            using var request = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            _request = request;
            var search = _searchText.Trim();

            try
            {
                if (debounce)
                    await Task.Delay(_searchDelay, _time, request.Token);

                SetLoadState(AdminLoadState.Loading);
                // Accounts already invited to the song, pending or not, cannot be invited again.
                if (_memberIds == null)
                {
                    var members = await _api.CoAuthors.GetMembersAsync(CoAuthorResource.Track, _track.Id, request.Token);
                    _memberIds = members.Select(member => member.UserId).ToHashSet(StringComparer.Ordinal);
                }

                var page = await _api.Admin.GetUsersAsync(
                    search.Length == 0 ? null : search,
                    pageNumber: 1,
                    AdminListViewModel<AdminUserRow>.PageSize,
                    request.Token);
                request.Token.ThrowIfCancellationRequested();
                lease.ThrowIfStale();
                _results = page.Items
                    .Select(user => new AdminUserOption(user.Id, user.Name))
                    .ToArray();
                SetLoadState(AdminLoadState.Ready);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested || !lease.IsCurrent)
            {
                // A newer search replaced this one.
            }
            catch (Exception)
            {
                // The dropdown reports the failure in its status entry, as in the WebApp.
                if (!request.IsCancellationRequested && lease.IsCurrent)
                    SetLoadState(AdminLoadState.Failed);
            }
            finally
            {
                if (ReferenceEquals(_request, request))
                    _request = null;
            }
        }

        void SetLoadState(AdminLoadState state)
        {
            _loadState = state;
            Options = BuildOptions();
        }

        IReadOnlyList<AdminTag> BuildTags() =>
        [
            .. _track.CoAuthors
                .Where(coAuthor => !_removedCoAuthorIds.Contains(coAuthor.UserId))
                .Select(coAuthor => new AdminTag(coAuthor.UserId, coAuthor.Name, IsRemovable: true)),
            .. _invited.Select(user => new AdminTag(user.UserId, user.Name, IsRemovable: true))
        ];

        IReadOnlyList<DropdownOption> BuildOptions()
        {
            var search = _searchText.Trim();
            var options = _track.CoAuthors
                .Where(coAuthor => coAuthor.UserId != _viewerId
                    && _removedCoAuthorIds.Contains(coAuthor.UserId)
                    && coAuthor.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))
                .Select(coAuthor => new DropdownOption(
                    coAuthor.UserId,
                    string.Format(CultureInfo.InvariantCulture, _restore, coAuthor.Name),
                    IsEnabled: true,
                    IsSelected: false))
                .ToList();

            if (CanInvite && _memberIds != null && _loadState == AdminLoadState.Ready)
            {
                options.AddRange(_results
                    .Where(user => user.UserId != _viewerId
                        && user.UserId != _track.OwnerUserId
                        && !_memberIds.Contains(user.UserId)
                        && !_invited.Any(invited => invited.UserId == user.UserId)
                        && !_track.CoAuthors.Any(coAuthor => coAuthor.UserId == user.UserId))
                    .Select(user => new DropdownOption(user.UserId, user.Name, IsEnabled: true, IsSelected: false)));
            }

            if (options.Count == 0)
                options.Add(new DropdownOption(Value: null, DescribeStatus(), IsEnabled: false, IsSelected: false));

            return options;
        }

        string DescribeStatus()
        {
            if (!CanInvite)
                return UiText.OnlyTheOwnerCanInvite;

            return _loadState switch
            {
                AdminLoadState.Failed => UiText.UsersCouldNotBeLoaded,
                AdminLoadState.Ready => UiText.NoUsersMatchThisSearch,
                _ => UiText.AdminSearchingUsers
            };
        }
    }
}
