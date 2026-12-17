using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Pages.Admin.Lists;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Admin.Users
{
    // Accounts are searched on the server one page at a time instead of listing every user, as in the WebApp.
    public sealed partial class AdminUserPickerViewModel : ObservableObject
    {
        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(300);

        readonly IMusifyApi _api;

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly TimeProvider _time;

        readonly AdminUserSelection _selection;

        readonly List<AdminUserOption> _selected = [];

        IReadOnlyList<AdminUserOption> _results = [];

        AdminLoadState _loadState = AdminLoadState.Loading;

        CancellationTokenSource? _request;

        string _searchText = string.Empty;

        bool _isActive;

        public AdminUserPickerViewModel(
            IMusifyApi api,
            SessionState session,
            BackgroundWork background,
            TimeProvider time,
            AdminUserSelection selection)
        {
            _api = api;
            _session = session;
            _background = background;
            _time = time;
            _selection = selection;
            Options = BuildOptions();
        }

        public event EventHandler? SelectionChanged;

        public bool IsMultiple => _selection == AdminUserSelection.Many;

        [ObservableProperty]
        public partial IReadOnlyList<DropdownOption> Options { get; private set; }

        public IReadOnlyList<AdminUserOption> SelectedUsers => _selected.ToArray();

        // The trigger lists every chosen name; the view ends a list that does not fit with an ellipsis.
        public string DisplayText => _selected.Count == 0
            ? IsMultiple ? UiText.AllOwners : string.Empty
            : string.Join(", ", _selected.Select(user => user.Name));

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value ?? string.Empty))
                    ScheduleSearch(debounce: true);
            }
        }

        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            ScheduleSearch(debounce: false);
        }

        public void Deactivate()
        {
            _isActive = false;
            _request?.Cancel();
            _request = null;
        }

        // Shows an existing choice, such as the current playlist owner, without reporting a change.
        public void Select(AdminUserOption user)
        {
            _selected.Clear();
            _selected.Add(user);
            OnSelectionUpdated();
        }

        public void Reset()
        {
            SetProperty(ref _searchText, string.Empty, nameof(SearchText));
            _selected.Clear();
            OnSelectionUpdated();
        }

        [RelayCommand]
        void Choose(DropdownOption? option)
        {
            if (option == null || !option.IsEnabled || option.Value == null)
                return;

            var user = _selected.Concat(_results).FirstOrDefault(candidate => candidate.UserId == option.Value);
            if (user == null)
                return;

            var isChosen = _selected.Any(candidate => candidate.UserId == user.UserId);
            if (!IsMultiple)
            {
                if (isChosen)
                    return;

                _selected.Clear();
                _selected.Add(user);
            }
            else if (isChosen)
            {
                _selected.RemoveAll(candidate => candidate.UserId == user.UserId);
            }
            else
            {
                _selected.Add(user);
            }

            OnSelectionUpdated();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        void OnSelectionUpdated()
        {
            OnPropertyChanged(nameof(SelectedUsers));
            OnPropertyChanged(nameof(DisplayText));
            Options = BuildOptions();
        }

        void ScheduleSearch(bool debounce)
        {
            if (_isActive)
                _background.Run(token => SearchAsync(debounce, token), "Search administration users");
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

        IReadOnlyList<DropdownOption> BuildOptions()
        {
            // Chosen accounts stay listed even when the current search does not return them.
            var users = _selected
                .Where(selected => !_results.Any(user => user.UserId == selected.UserId))
                .Concat(_results);
            var options = users
                .Select(user => new DropdownOption(
                    user.UserId,
                    user.Name,
                    IsEnabled: true,
                    IsSelected: _selected.Any(selected => selected.UserId == user.UserId)))
                .ToList();

            var status = _loadState switch
            {
                AdminLoadState.Loading => UiText.AdminSearchingUsers,
                AdminLoadState.Failed => UiText.UsersCouldNotBeLoaded,
                _ => _results.Count == 0 ? UiText.NoUsersMatchThisSearch : null
            };
            if (status != null)
                options.Add(new DropdownOption(Value: null, status, IsEnabled: false, IsSelected: false));

            return options;
        }
    }
}
