using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.ViewModels
{
    public sealed partial class TrackViewModel : ObservableObject
    {
        readonly Func<TrackViewModel, Task> _play;

        readonly Func<TrackViewModel, Task> _toggleLike;

        readonly Func<Guid, Task>? _selectQueueEntry;

        readonly Func<bool>? _canSelectQueueEntry;

        readonly string? _coverUrl;

        [ObservableProperty]
        bool _isLiked;

        [ObservableProperty]
        bool _isAlbumTrackSelected;

        [ObservableProperty]
        bool _isFilteredOutOfAlbumSearch;

        [ObservableProperty]
        int _rowNumber;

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
                () => QueueEntryId.HasValue && _selectQueueEntry != null
                    ? _selectQueueEntry(QueueEntryId.Value)
                    : _play(this),
                () => CanPlay && (QueueEntryId == null || _canSelectQueueEntry?.Invoke() != false));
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
                .ToString(Track.Duration >= 3600 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.CurrentCulture);

        public string AddedDateText => FormatAddedDate(Track.CreatedAt);

        public string? CoverUrl => _coverUrl;

        public bool CanPlay => string.Equals(Track.AudioStatus, "Completed", StringComparison.OrdinalIgnoreCase);

        public AsyncRelayCommand PlayCommand { get; }

        public AsyncRelayCommand ToggleLikeCommand { get; }

        static string FormatAddedDate(DateTime date)
        {
            var utcDate = date.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(date, DateTimeKind.Utc)
                : date.ToUniversalTime();

            return utcDate.ToString("MMM d, yyyy", CultureInfo.GetCultureInfo("en-US"));
        }
    }
}
