using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Native.Core.Models.Tracks;
using Native.Core.Shared;

namespace Native.Core.ViewModels
{
    public sealed partial class TrackViewModel : ObservableObject
    {
        private readonly Func<TrackViewModel, Task> _play;

        private readonly Func<TrackViewModel, Task> _toggleLike;

        private readonly Func<Guid, Task>? _selectQueueEntry;

        private readonly Func<bool>? _canSelectQueueEntry;

        private readonly string? _coverUrl;

        [ObservableProperty]
        private bool _isLiked;

        [ObservableProperty]
        private bool _isAlbumTrackSelected;

        [ObservableProperty]
        private bool _isFilteredOutOfAlbumSearch;

        [ObservableProperty]
        private int _rowNumber;

        public TrackViewModel(
            Track track,
            Func<TrackViewModel, Task> play,
            Func<TrackViewModel, Task> toggleLike,
            bool isLiked,
            string? coverUrl,
            Guid? queueEntryId,
            Func<Guid, Task>? selectQueueEntry,
            Func<bool>? canSelectQueueEntry)
        {
            Track = track;
            _play = play;
            _toggleLike = toggleLike;
            _selectQueueEntry = selectQueueEntry;
            _canSelectQueueEntry = canSelectQueueEntry;
            _coverUrl = coverUrl;
            QueueEntryId = queueEntryId;
            _isLiked = isLiked;

            PlayCommand = new AsyncRelayCommand(
                () => QueueEntryId is Guid entryId && _selectQueueEntry is not null
                    ? _selectQueueEntry(entryId)
                    : _play(this),
                () => CanPlay && (QueueEntryId is null || _canSelectQueueEntry?.Invoke() != false));
            ToggleLikeCommand = new AsyncRelayCommand(() => _toggleLike(this), canExecute: null);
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

        public string DurationText =>
            TimeSpan.FromSeconds(Math.Max(0, Track.Duration))
                .ToString(Track.Duration >= 3600 ? @"h\:mm\:ss" : @"m\:ss");

        public string AddedDateText => FormatAddedDate(Track.CreatedAt);

        public string? CoverUrl => _coverUrl;

        public bool CanPlay => string.Equals(Track.AudioStatus, "Completed", StringComparison.OrdinalIgnoreCase);

        public AsyncRelayCommand PlayCommand { get; }

        public AsyncRelayCommand ToggleLikeCommand { get; }

        private static string FormatAddedDate(DateTime date)
        {
            var utcDate = date.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(date, DateTimeKind.Utc)
                : date.ToUniversalTime();

            return utcDate.ToString("MMM d, yyyy", CultureInfo.GetCultureInfo("en-US"));
        }
    }
}
