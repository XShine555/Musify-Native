using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Services.Background;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Pages.Admin.Lists
{
    // One infinitely scrolled administration list. Search text reloads the list after the web's typing delay.
    public abstract partial class AdminListViewModel<TRow> : ObservableObject, IAdminListViewModel
    {
        public const int PageSize = 25;

        static readonly TimeSpan _searchDelay = TimeSpan.FromMilliseconds(300);

        readonly SessionState _session;

        readonly BackgroundWork _background;

        readonly TimeProvider _time;

        readonly string _operation;

        CancellationTokenSource? _request;

        int _nextPage = 1;

        readonly IErrorReporter _errors;

        bool _isActive;

        // Rows of another query are not worth keeping on screen while the next one loads.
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
            _time = time;
            _operation = operation;
            Items.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        }

        public ObservableCollection<TRow> Items { get; } = [];

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        public partial bool IsLoading { get; private set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        public partial bool HasLoadError { get; private set; }

        [ObservableProperty]
        public partial bool HasMore { get; private set; }

        // The first page of a new list or query is being read.
        [ObservableProperty]
        public partial bool IsPending { get; private set; }

        [ObservableProperty]
        public partial bool IsLoadingMore { get; private set; }

        // Kept for diagnostics; the list shows the web's generic retry message.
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
                ScheduleReload(debounce: true);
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
            ScheduleReload(debounce: false);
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
                _background.Run(token => LoadPageAsync(debounce: false, token), _operation);
        }

        [RelayCommand]
        Task RetryAsync(CancellationToken cancellationToken) =>
            IsLoading ? Task.CompletedTask : LoadPageAsync(debounce: false, cancellationToken);

        protected void ReloadForNewQuery()
        {
            _isQueryChanged = true;
            ScheduleReload(debounce: false);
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

        protected void ScheduleReload(bool debounce)
        {
            if (_isActive)
                _background.Run(token => ReloadAsync(debounce, token), _operation);
        }

        Task ReloadAsync(bool debounce, CancellationToken cancellationToken)
        {
            CancelRequest();
            _nextPage = 1;
            HasMore = false;
            return LoadPageAsync(debounce, cancellationToken);
        }

        void CancelRequest()
        {
            var request = _request;
            _request = null;
            request?.Cancel();
            IsLoading = false;
            IsPending = false;
            IsLoadingMore = false;
        }

        async Task LoadPageAsync(bool debounce, CancellationToken cancellationToken)
        {
            using var lease = _session.Capture(AuthRequirement.Optional, cancellationToken);
            if (lease.User?.IsAdministrator != true)
                return;

            var pageNumber = _nextPage;
            using var request = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
            _request = request;
            IsLoading = true;
            HasLoadError = false;

            try
            {
                if (debounce)
                    await Task.Delay(_searchDelay, _time, request.Token);

                IsPending = pageNumber == 1 && (_isQueryChanged || Items.Count == 0);
                IsLoadingMore = pageNumber > 1;
                var page = await ReadPageAsync(pageNumber, request.Token);
                request.Token.ThrowIfCancellationRequested();
                lease.ThrowIfStale();

                if (pageNumber == 1)
                    Items.Clear();

                foreach (var row in page.Rows)
                    Items.Add(row);

                _nextPage = pageNumber + 1;
                _isQueryChanged = false;
                HasMore = page.HasNextPage;
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested || !lease.IsCurrent)
            {
                // A newer search or another account replaced this request.
            }
            catch (Exception exception)
            {
                if (!request.IsCancellationRequested && lease.IsCurrent)
                {
                    _errors.Record(exception, _operation);
                    LoadError = UserFacingError.Describe(exception);
                    HasLoadError = true;
                }
            }
            finally
            {
                if (ReferenceEquals(_request, request))
                {
                    _request = null;
                    IsLoading = false;
                    IsPending = false;
                    IsLoadingMore = false;
                }
            }
        }
    }
}
