using Native.Models;

namespace Native.ViewModels;

public sealed class TrackViewModel : ObservableObject
{
    private readonly Func<TrackViewModel, Task> _play;
    private readonly Func<TrackViewModel, Task> _toggleLike;
    private readonly Func<Guid, Task>? _selectQueueEntry;
    private readonly Func<bool>? _canSelectQueueEntry;
    private readonly string? _coverUrl;
    private bool _isLiked;
    private bool _isAlbumTrackSelected;
    private int _rowNumber;

    public TrackViewModel(Track track, Func<TrackViewModel, Task> play, Func<TrackViewModel, Task> toggleLike,
        bool isLiked = false, string? coverUrl = null, Guid? queueEntryId = null, Func<Guid, Task>? selectQueueEntry = null,
        Func<bool>? canSelectQueueEntry = null)
    {
        Track = track;
        _play = play;
        _toggleLike = toggleLike;
        _selectQueueEntry = selectQueueEntry;
        _canSelectQueueEntry = canSelectQueueEntry;
        _coverUrl = coverUrl;
        QueueEntryId = queueEntryId;
        _isLiked = isLiked;
        PlayCommand = new AsyncRelayCommand(() => QueueEntryId is Guid entryId && _selectQueueEntry is not null
            ? _selectQueueEntry(entryId)
            : _play(this), () => CanPlay && (QueueEntryId is null || _canSelectQueueEntry?.Invoke() != false));
        ToggleLikeCommand = new AsyncRelayCommand(() => _toggleLike(this));
    }

    public Track Track { get; }
    public Guid Id => Track.Id;
    public Guid? QueueEntryId { get; }
    public string Title => Track.Title;
    public string ArtistName => string.IsNullOrWhiteSpace(Track.Artist) ? "Unknown artist" : Track.Artist;
    public string AlbumTitle => string.Empty;
    public string AudioStatusText => Track.AudioStatus.ToLowerInvariant() switch
    {
        "pending" => "Queued",
        "processing" => "Processing",
        "completed" => "Processed",
        "failed" => "Errors",
        _ => "Queued"
    };
    public bool HasAudioError => string.Equals(Track.AudioStatus, "Failed", StringComparison.OrdinalIgnoreCase);
    public bool IsQueued => !CanPlay && !HasAudioError;
    public int RowNumber { get => _rowNumber; set => SetProperty(ref _rowNumber, value); }
    public string DurationText => TimeSpan.FromSeconds(Math.Max(0, Track.Duration)).ToString(Track.Duration >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
    public string? CoverUrl => _coverUrl;
    public bool CanPlay => string.Equals(Track.AudioStatus, "Completed", StringComparison.OrdinalIgnoreCase);
    public bool IsLiked { get => _isLiked; set => SetProperty(ref _isLiked, value); }
    public bool IsAlbumTrackSelected { get => _isAlbumTrackSelected; set => SetProperty(ref _isAlbumTrackSelected, value); }
    public AsyncRelayCommand PlayCommand { get; }
    public AsyncRelayCommand ToggleLikeCommand { get; }
}
