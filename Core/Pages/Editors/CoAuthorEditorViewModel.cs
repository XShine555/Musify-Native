using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.CoAuthors;
using Musify.Native.Core.Models.Users;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Editors
{
    public sealed partial class CoAuthorEditorViewModel(
        IMusifyApi api, SessionState session, TimeProvider time, IErrorReporter errors) : ObservableObject
    {
        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(250);

        readonly LatestRequest _loadRequest = new LatestRequest(session, time);

        readonly LatestRequest _searchRequest = new LatestRequest(session, time);

        IReadOnlyList<CoAuthorChoice> _saved = [];

        long _generation;

        Guid? _id;

        CoAuthorResource _resource;

        string? _ownerId;

        [ObservableProperty]
        public partial IReadOnlyList<CoAuthorChoice> Members { get; private set; } = [];

        [ObservableProperty]
        public partial IReadOnlyList<UserSummary> Results { get; private set; } = [];

        [ObservableProperty]
        public partial bool IsReady { get; private set; }

        [ObservableProperty]
        public partial bool IsLoading { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasLoadError))]
        public partial string LoadError { get; private set; } = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSearchMessage))]
        public partial string SearchMessage { get; private set; } = string.Empty;

        public bool HasLoadError => LoadError.Length != 0;

        public bool HasSearchMessage => SearchMessage.Length != 0;

        [ObservableProperty]
        public partial string Query { get; set; } = string.Empty;

        bool IsOwnerSession => session.IsSignedIn && session.Generation == _generation;

        [ObservableProperty]
        public partial bool IsEnabled { get; private set; }

        public void Reset(CoAuthorResource resource, Guid? id, string? ownerId, bool isEnabled)
        {
            _loadRequest.Cancel();
            _searchRequest.Cancel();
            _resource = resource;
            _id = id;
            _ownerId = ownerId;
            _generation = session.Generation;
            IsEnabled = isEnabled;
            _saved = [];
            Members = [];
            IsReady = false;
            IsLoading = false;
            LoadError = string.Empty;
            Query = string.Empty;
            Results = [];
            SearchMessage = string.Empty;
        }

        [RelayCommand]
        public async Task LoadAsync(CancellationToken cancellationToken)
        {
            if (!IsEnabled || !_id.HasValue || IsLoading || IsReady || !IsOwnerSession)
                return;

            var id = _id.Value;
            IsLoading = true;
            LoadError = string.Empty;

            var result = await _loadRequest.RunAsync(
                async (_, token) =>
                {
                    var members = await api.CoAuthors.GetMembersAsync(_resource, id, token);
                    token.ThrowIfCancellationRequested();

                    _saved = members.Select(ToChoice).ToArray();
                    Members = _saved;
                    IsReady = true;
                },
                TimeSpan.Zero,
                cancellationToken);

            if (!result.IsLatest)
                return;

            IsLoading = false;
            if (result.Error == null)
                return;

            errors.Record(result.Error, "Load co-authors");
            LoadError = UiTextFormatter.Format(
                UiText.CoAuthorsLoadErrorFormat,
                UserFacingError.Describe(result.Error));
        }

        partial void OnQueryChanged(string value)
        {
            Results = [];
            SearchMessage = string.Empty;
            SearchCommand.Execute(null);
        }

        [RelayCommand(AllowConcurrentExecutions = true)]
        async Task SearchAsync(CancellationToken cancellationToken)
        {
            var query = Query.Trim();
            if (query.Length == 0 || !IsReady || !IsOwnerSession)
            {
                _searchRequest.Cancel();
                return;
            }

            SearchMessage = UiText.SearchingUsers;

            var result = await _searchRequest.RunAsync(
                async (_, token) =>
                {
                    var page = await api.Users.SearchUsersAsync(query, 1, 5, token);
                    token.ThrowIfCancellationRequested();

                    Results = page.Items.Where(user => user.Id != _ownerId
                        && Members.All(member => member.UserId != user.Id)).ToArray();
                    SearchMessage = Results.Count == 0 ? UiText.NoUsersFound : string.Empty;
                },
                _searchDelay,
                cancellationToken);

            if (result.Error == null)
                return;

            errors.Record(result.Error, "Search co-authors");
            SearchMessage = UiTextFormatter.Format(
                UiText.CoAuthorsSearchErrorFormat,
                UserFacingError.Describe(result.Error));
        }

        [RelayCommand]
        void Add(UserSummary? user)
        {
            if (user == null || !IsReady || !Results.Contains(user))
                return;

            var existing = _saved.FirstOrDefault(member => member.UserId == user.Id);
            Members = [.. Members, existing ?? new CoAuthorChoice(user.Id, user.Name, CoAuthorStatus.Pending)];
            Query = string.Empty;
        }

        [RelayCommand]
        void Remove(CoAuthorChoice? member)
        {
            if (member == null || !IsReady)
                return;

            Members = Members.Where(item => item.UserId != member.UserId).ToArray();
        }

        public async Task SaveAsync(CancellationToken cancellationToken)
        {
            if (!IsEnabled)
                return;

            if (!_id.HasValue || !IsReady)
                throw new UserMessageException(UiText.CoAuthorsMustLoad);

            var id = _id.Value;
            var resource = _resource;
            var desired = Members;
            using var lease = session.Capture(AuthRequirement.Required, cancellationToken);
            if (lease.Generation != _generation)
                throw new OperationCanceledException(lease.Token);

            foreach (var removed in _saved.Where(member => desired.All(item => item.UserId != member.UserId)))
            {
                try
                {
                    await api.CoAuthors.RemoveAsync(resource, id, removed.UserId, lease.Token);
                }
                catch (MusifyApiException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
                {
                    var actual = await api.CoAuthors.GetMembersAsync(resource, id, lease.Token);
                    if (actual.Any(item => item.UserId == removed.UserId))
                        throw;
                }

                lease.ThrowIfStale();
                _saved = _saved.Where(member => member.UserId != removed.UserId).ToArray();
            }

            foreach (var added in desired.Where(member => _saved.All(item => item.UserId != member.UserId)))
            {
                CoAuthorMember? member;
                try
                {
                    member = await api.CoAuthors.InviteAsync(resource, id, added.UserId, lease.Token);
                }
                catch (MusifyApiException exception) when (exception.StatusCode == HttpStatusCode.Conflict)
                {
                    var actual = await api.CoAuthors.GetMembersAsync(resource, id, lease.Token);
                    member = actual.FirstOrDefault(item => item.UserId == added.UserId);
                    if (member == null)
                        throw;
                }

                lease.ThrowIfStale();
                _saved = [.. _saved, ToChoice(member)];
            }
        }

        static CoAuthorChoice ToChoice(CoAuthorMember member) => new CoAuthorChoice(
            member.UserId, member.Name, member.Status);
    }
}
