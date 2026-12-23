using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    public abstract partial class AdminListViewModel<TRow> : ObservableObject, IAdminListViewModel
    {
        public const int PageSize = 25;

        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(300);

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly LatestRequest _request;

        readonly string _operation;

        readonly IErrorReporter _errors;

        int _nextPage = 1;

        bool _isActive;

        bool _isQueryChanged;

        string _searchText = string.Empty;

        protected AdminListViewModel(
            SessionState session,
            BackgroundWork background,
            TimeProvider time,
            IErrorReporter errors,
            string operation)
        {
            _session = session;
            _errors = errors;
            _background = background;
            _request = new LatestRequest(session, time);
            _operation = operation;
            Items.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        }

        public BatchedObservableCollection<TRow> Items { get; } = [];

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        public partial bool IsLoading { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        public partial bool HasLoadError { get; private set; }

        [ObservableProperty]
        public partial bool HasMore { get; private set; }

        [ObservableProperty]
        public partial bool IsPending { get; private set; }

        [ObservableProperty]
        public partial bool IsLoadingMore { get; private set; }

        [ObservableProperty]
        public partial string LoadError { get; private set; } = string.Empty;

        public bool IsEmpty => Items.Count == 0 && !IsLoading && !HasLoadError;

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (!SetProperty(ref _searchText, value ?? string.Empty))
                    return;

                _isQueryChanged = true;
                ScheduleReload(_searchDelay);
            }
        }

        protected string? Search => _searchText.Trim().Length == 0 ? null : _searchText.Trim();

        public void Activate()
        {
            if (_isActive)
                return;

            _isActive = true;
            SetProperty(ref _searchText, string.Empty, nameof(SearchText));
            OnActivated();
            _isQueryChanged = true;
            ScheduleReload(TimeSpan.Zero);
        }

        public void Deactivate()
        {
            _isActive = false;
            CancelRequest();
            OnDeactivated();
        }

        public void RequestNextPage()
        {
            if (_isActive && !IsLoading && !HasLoadError && HasMore)
                _background.Run(token => LoadPageAsync(TimeSpan.Zero, token), _operation);
        }

        [RelayCommand]
        Task RetryAsync(CancellationToken cancellationToken) =>
            IsLoading ? Task.CompletedTask : LoadPageAsync(TimeSpan.Zero, cancellationToken);

        protected void ReloadForNewQuery()
        {
            _isQueryChanged = true;
            ScheduleReload(TimeSpan.Zero);
        }

        protected void ReplaceItem(TRow current, TRow changed)
        {
            var index = Items.IndexOf(current);
            if (index >= 0)
                Items[index] = changed;
        }

        protected void RemoveItem(TRow row) => Items.Remove(row);

        protected virtual void OnActivated()
        {
        }

        protected virtual void OnDeactivated()
        {
        }

        protected abstract Task<AdminRowPage<TRow>> ReadPageAsync(int pageNumber, CancellationToken cancellationToken);

        void ScheduleReload(TimeSpan delay)
        {
            if (_isActive)
                _background.Run(token => ReloadAsync(delay, token), _operation);
        }

        Task ReloadAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            CancelRequest();
            _nextPage = 1;
            HasMore = false;

            return LoadPageAsync(delay, cancellationToken);
        }

        void CancelRequest()
        {
            _request.Cancel();
            ShowIdle();
        }

        void ShowIdle()
        {
            IsLoading = false;
            IsPending = false;
            IsLoadingMore = false;
        }

        async Task LoadPageAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            if (_session.CurrentUser?.IsAdministrator != true)
                return;

            IsLoading = true;
            HasLoadError = false;

            var result = await _request.RunAsync((_, token) => ShowNextPageAsync(token), delay, cancellationToken);
            if (!result.IsLatest)
                return;

            ShowIdle();
            if (result.Error == null)
                return;

            _errors.Record(result.Error, _operation);
            LoadError = UserFacingError.Describe(result.Error);
            HasLoadError = true;
        }

        async Task ShowNextPageAsync(CancellationToken cancellationToken)
        {
            var pageNumber = _nextPage;
            IsPending = pageNumber == 1 && (_isQueryChanged || Items.Count == 0);
            IsLoadingMore = pageNumber > 1;

            var page = await ReadPageAsync(pageNumber, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            if (pageNumber == 1)
                Items.ReplaceAll(page.Rows);
            else
                Items.AppendRange(page.Rows);

            _nextPage = pageNumber + 1;
            _isQueryChanged = false;
            HasMore = page.HasNextPage;
        }
    }
}
