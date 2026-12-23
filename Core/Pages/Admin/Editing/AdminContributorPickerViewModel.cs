using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Errors;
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
    public sealed partial class AdminContributorPickerViewModel : ObservableObject
    {
        const string SearchOperation = "Search administration contributors";

        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(250);

        static readonly CompositeFormat _restore = CompositeFormat.Parse(UiText.RestoreContributorFormat);

        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly IErrorReporter _errors;

        readonly LatestRequest _request;

        readonly AdminTrack _track;

        readonly List<string> _removedCoAuthorIds = [];

        readonly List<AdminUserOption> _invited = [];

        IReadOnlyList<AdminUserOption> _results = [];

        HashSet<string>? _memberIds;

        AdminLoadState _loadState = AdminLoadState.Loading;

        string? _viewerId;

        string _searchText = string.Empty;

        bool _isActive;

        public AdminContributorPickerViewModel(
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            TimeProvider time,
            IErrorReporter errors,
            AdminTrack track)
        {
            _api = api;
            _session = session;
            _background = background;
            _errors = errors;
            _request = new LatestRequest(session, time);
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
                ScheduleSearch(_searchDelay);
            }
        }

        public void Open()
        {
            _viewerId = _session.AccountId;
            _isActive = true;
            Options = BuildOptions();
            ScheduleSearch(TimeSpan.Zero);
        }

        public void Close()
        {
            _isActive = false;
            _request.Cancel();
        }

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

        void ScheduleSearch(TimeSpan delay)
        {
            if (_isActive && CanInvite)
                _background.Run(token => SearchAsync(delay, token), SearchOperation);
        }

        async Task SearchAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            if (_session.CurrentUser?.IsAdministrator != true)
                return;

            var result = await _request.RunAsync((_, token) => ShowMatchesAsync(token), delay, cancellationToken);
            if (!result.IsLatest || result.Error == null)
                return;

            _errors.Record(result.Error, SearchOperation);
            SetLoadState(AdminLoadState.Failed);
        }

        async Task ShowMatchesAsync(CancellationToken cancellationToken)
        {
            var search = _searchText.Trim();
            SetLoadState(AdminLoadState.Loading);
            if (_memberIds == null)
            {
                var members = await _api.CoAuthors.GetMembersAsync(CoAuthorResource.Track, _track.Id, cancellationToken);
                _memberIds = members.Select(member => member.UserId).ToHashSet(StringComparer.Ordinal);
            }

            var page = await _api.Admin.GetUsersAsync(
                search.Length == 0 ? null : search,
                pageNumber: 1,
                AdminListViewModel<AdminUserRow>.PageSize,
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            _results = page.Items.Select(user => new AdminUserOption(user.Id, user.Name)).ToArray();
            SetLoadState(AdminLoadState.Ready);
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
