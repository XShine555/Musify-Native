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
        IReadOnlyList<CoAuthorChoice> _saved = [];

        long _generation;

        Guid? _id;

        CoAuthorResource _resource;

        string? _ownerId;

        int _revision;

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

        [ObservableProperty]
        public partial bool IsEnabled { get; private set; }

        public void Reset(CoAuthorResource resource, Guid? id, string? ownerId, bool isEnabled)
        {
            _revision++;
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
            if (!IsEnabled || !_id.HasValue || IsLoading || IsReady)
                return;

            var revision = _revision;
            using var lease = session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.Generation != _generation || lease.UserId == null)
                return;

            IsLoading = true;
            LoadError = string.Empty;
            try
            {
                var members = await api.CoAuthors.GetMembersAsync(_resource, _id.Value, lease.Token);
                lease.ThrowIfStale();
                if (_revision != revision)
                    return;

                _saved = members.Select(ToChoice).ToArray();
                Members = _saved;
                IsReady = true;
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                // Closing the editor or switching accounts invalidates the request.
            }
            catch (Exception exception)
            {
                if (_revision == revision && lease.IsCurrent)
                {
                    errors.Record(exception, "Load co-authors");
                    LoadError = UiTextFormatter.Format(UiText.CoAuthorsLoadErrorFormat, UserFacingError.Describe(exception));
                }
            }
            finally
            {
                if (_revision == revision)
                    IsLoading = false;
            }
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
            if (query.Length == 0 || !IsReady)
                return;

            var revision = _revision;
            using var lease = session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.Generation != _generation || lease.UserId == null)
                return;

            SearchMessage = UiText.SearchingUsers;
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), time, lease.Token);
                var page = await api.Users.SearchUsersAsync(query, 1, 5, lease.Token);
                lease.ThrowIfStale();
                if (_revision != revision || Query.Trim() != query)
                    return;

                Results = page.Items.Where(user => user.Id != _ownerId
                    && Members.All(member => member.UserId != user.Id)).ToArray();
                SearchMessage = Results.Count == 0 ? UiText.NoUsersFound : string.Empty;
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                // A more recent search or account has replaced this request.
            }
            catch (Exception exception)
            {
                if (lease.IsCurrent && _revision == revision && Query.Trim() == query)
                {
                    errors.Record(exception, "Search co-authors");
                    SearchMessage = UiTextFormatter.Format(
                        UiText.CoAuthorsSearchErrorFormat,
                        UserFacingError.Describe(exception));
                }
            }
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
