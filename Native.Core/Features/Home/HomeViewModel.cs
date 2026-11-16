using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Native.Core.Models;
using Native.Core.Playback;
using Native.Core.Services;
using Native.Core.ViewModels;

namespace Native.Core.Features.Home;

public sealed class HomeViewModel : ObservableObject
{
    private readonly MusifyApiClient? _api;
    private readonly Func<Track, TrackViewModel> _createTrack;
    private readonly Func<CollectionViewModel, Task> _openCollection;
    private readonly Func<CollectionViewModel, Task> _playCollection;
    private readonly Func<IReadOnlyList<TrackViewModel>, Task> _playTracks;
    private readonly Func<PlaybackContext, PlaybackStart, Task> _startRemotePlayback;
    private readonly bool _hasRemotePlayback;
    private readonly Func<bool> _isSignedIn;
    private readonly Func<string?> _currentUserId;
    private readonly Func<int> _accountGeneration;
    private bool _hasListeningStats;
    private int _requestId;

    public HomeViewModel(MusifyApiClient? api, Func<Track, TrackViewModel> createTrack,
        Func<CollectionViewModel, Task> openCollection, Func<CollectionViewModel, Task> playCollection,
        Func<IReadOnlyList<TrackViewModel>, Task> playTracks,
        Func<PlaybackContext, PlaybackStart, Task> startRemotePlayback, bool hasRemotePlayback,
        Func<bool> isSignedIn, Func<string?> currentUserId, Func<int> accountGeneration,
        ICommand signInCommand, ICommand exploreCommand)
    {
        _api = api;
        _createTrack = createTrack;
        _openCollection = openCollection;
        _playCollection = playCollection;
        _playTracks = playTracks;
        _startRemotePlayback = startRemotePlayback;
        _hasRemotePlayback = hasRemotePlayback;
        _isSignedIn = isSignedIn;
        _currentUserId = currentUserId;
        _accountGeneration = accountGeneration;
        SignInCommand = signInCommand;
        ExploreCommand = exploreCommand;
        ListenNowCommand = new AsyncRelayCommand(ListenNowAsync,
            () => RecentTracks.Count > 0 || Mixes.Any(collection => collection.Mix?.ItemCount > 0));

        RecentTracks.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasRecentTracks));
            NotifyPresentation();
        };
        Mixes.CollectionChanged += (_, _) => NotifyPresentation();
        HomePlaylists.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasHomePlaylists));
            NotifyPresentation();
        };
    }

    public ObservableCollection<TrackViewModel> RecentTracks { get; } = [];
    public ObservableCollection<CollectionViewModel> HomePlaylists { get; } = [];
    public ObservableCollection<CollectionViewModel> Mixes { get; } = [];
    public int ListeningTracksThisWeek { get; private set; }
    public int ListeningSecondsThisWeek { get; private set; }
    public int ListeningStreakDays { get; private set; }
    public bool HasListeningStats => _hasListeningStats;
    public bool HasHomeContent => RecentTracks.Count > 0 || Mixes.Count > 0 || HomePlaylists.Count > 0;
    public bool HasHomePlaylists => HomePlaylists.Count > 0;
    public bool HasRecentTracks => RecentTracks.Count > 0;
    public bool IsAnonymousHome => !_isSignedIn();
    public string HomeNewSongsText => HasHomeContent && HasListeningStats ? ListeningTracksThisWeek.ToString() : "0";
    public string HomeListeningTimeText => HasHomeContent && HasListeningStats
        ? $"{ListeningSecondsThisWeek / 3600}h {ListeningSecondsThisWeek % 3600 / 60}m" : "0h 0m";
    public string HomeStreakText => $"{(HasHomeContent && HasListeningStats ? ListeningStreakDays : 0)} days";
    public string ListeningTimeThisWeekText => TimeSpan.FromSeconds(Math.Max(0, ListeningSecondsThisWeek)).ToString(@"h\:mm");
    public ICommand SignInCommand { get; }
    public ICommand ExploreCommand { get; }
    public IAsyncRelayCommand ListenNowCommand { get; }

    public HomeLoadRequest BeginLoad(string userId, int accountGeneration) =>
        new(Interlocked.Increment(ref _requestId), userId, accountGeneration);

    public void InvalidatePendingRequests() => Interlocked.Increment(ref _requestId);

    public void NotifyAccountStateChanged() => OnPropertyChanged(nameof(IsAnonymousHome));

    public void SetHomePlaylists(IEnumerable<CollectionViewModel> playlists) => Replace(HomePlaylists, playlists);

    public void ClearForAnonymousInitialization()
    {
        InvalidatePendingRequests();
        Clear(Mixes);
        SetListeningStatsAvailable(false);
    }

    public void ClearForViewerChange()
    {
        InvalidatePendingRequests();
        Clear(RecentTracks);
        Clear(Mixes);
        Clear(HomePlaylists);
        ListeningTracksThisWeek = 0;
        ListeningSecondsThisWeek = 0;
        ListeningStreakDays = 0;
        OnPropertyChanged(nameof(ListeningTracksThisWeek));
        OnPropertyChanged(nameof(ListeningSecondsThisWeek));
        OnPropertyChanged(nameof(ListeningStreakDays));
        OnPropertyChanged(nameof(ListeningTimeThisWeekText));
        SetListeningStatsAvailable(false);
    }

    public async Task<Exception?> LoadMixesAsync(HomeLoadRequest request, CancellationToken cancellationToken)
    {
        if (_api is null) return null;
        IReadOnlyList<Mix> mixes;
        try
        {
            mixes = await _api.GetMixesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception error) { return IsCurrentViewer(request) ? error : null; }

        if (IsLatestRequest(request))
            Replace(Mixes, mixes.Take(6).Select(mix => new CollectionViewModel(mix.Title, mix.Subtitle,
                mix.ItemCount, _openCollection, _playCollection, mix: mix)));
        return null;
    }

    public async Task<IReadOnlyList<Exception>> LoadListeningDataAsync(HomeLoadRequest request, CancellationToken cancellationToken)
    {
        var errors = new List<Exception>(2);
        if (_api is null || !IsCurrentViewer(request)) return errors;
        if (IsLatestRequest(request)) SetListeningStatsAvailable(false);

        var historyResult = await TryLoadAsync(() => _api.GetListeningHistoryAsync(request.UserId, cancellationToken), cancellationToken);
        if (!IsCurrentViewer(request)) return errors;
        if (historyResult.Error is null)
        {
            if (IsLatestRequest(request)) Replace(RecentTracks, historyResult.Value!.Take(10).Select(_createTrack));
        }
        else errors.Add(historyResult.Error);

        var statsResult = await TryLoadAsync(() => _api.GetListeningStatsAsync(request.UserId, cancellationToken), cancellationToken);
        if (!IsCurrentViewer(request)) return errors;
        if (statsResult.Error is null)
        {
            if (IsLatestRequest(request))
            {
                ListeningTracksThisWeek = statsResult.Value!.TracksThisWeek;
                ListeningSecondsThisWeek = statsResult.Value.SecondsThisWeek;
                ListeningStreakDays = statsResult.Value.StreakDays;
                SetListeningStatsAvailable(true);
                OnPropertyChanged(nameof(ListeningTracksThisWeek));
                OnPropertyChanged(nameof(ListeningSecondsThisWeek));
                OnPropertyChanged(nameof(ListeningStreakDays));
                OnPropertyChanged(nameof(ListeningTimeThisWeekText));
                NotifyPresentation();
            }
        }
        else errors.Add(statsResult.Error);
        return errors;
    }

    private bool IsLatestRequest(HomeLoadRequest request) =>
        request.RequestId == Volatile.Read(ref _requestId) && IsCurrentViewer(request);

    private bool IsCurrentViewer(HomeLoadRequest request) =>
        request.AccountGeneration == _accountGeneration() && request.UserId == _currentUserId();

    private void SetListeningStatsAvailable(bool isAvailable)
    {
        if (_hasListeningStats == isAvailable) return;
        _hasListeningStats = isAvailable;
        OnPropertyChanged(nameof(HasListeningStats));
        NotifyPresentation();
    }

    private void NotifyPresentation()
    {
        OnPropertyChanged(nameof(HasHomeContent));
        OnPropertyChanged(nameof(HomeNewSongsText));
        OnPropertyChanged(nameof(HomeListeningTimeText));
        OnPropertyChanged(nameof(HomeStreakText));
        ListenNowCommand.NotifyCanExecuteChanged();
    }

    private async Task ListenNowAsync()
    {
        if (RecentTracks.Count > 0)
        {
            if (_hasRemotePlayback && _isSignedIn())
                await _startRemotePlayback(new SelectionPlaybackContext(RecentTracks.Select(track => track.Id).ToArray()), new BeginningPlaybackStart());
            else
                await _playTracks(RecentTracks.ToArray());
            return;
        }

        var mix = Mixes.FirstOrDefault(collection => collection.Mix?.ItemCount > 0);
        if (mix is not null) await _playCollection(mix);
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> values)
    {
        target.Clear();
        foreach (var item in values) target.Add(item);
    }

    private static void Clear<T>(ObservableCollection<T> target) => target.Clear();

    private static async Task<(T? Value, Exception? Error)> TryLoadAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        try { return (await action(), null); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception error) { return (default, error); }
    }

}
