using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.ViewModels
{
    public sealed partial class TrackViewModel : ObservableObject
    {
        readonly ITrackActions _actions;

        readonly string? _coverUrl;

        [ObservableProperty]
        bool _isLiked;

        [ObservableProperty]
        bool _isAlbumTrackSelected;

        [ObservableProperty]
        bool _isFilteredOutOfAlbumSearch;

        [ObservableProperty]
        int _rowNumber;

        public TrackViewModel(Track track, ITrackActions actions, TrackRowOptions options)
        {
            Track = track;
            _actions = actions;
            _coverUrl = options.CoverUrl;
            QueueEntryId = options.QueueEntryId;
            _isLiked = options.IsLiked;

            PlayCommand = new AsyncRelayCommand(
                () => QueueEntryId.HasValue
                    ? _actions.SelectQueueEntryAsync(QueueEntryId.Value)
                    : _actions.PlayAsync(this),
                () => CanPlay && (!QueueEntryId.HasValue || _actions.CanSelectQueueEntry));
            ToggleLikeCommand = new AsyncRelayCommand(
                cancellationToken => _actions.ToggleLikeAsync(this, cancellationToken));
        }

        public Track Track { get; }

        internal int? ListTrackCount { get; set; }

        public Guid Id => Track.Id;

        public Guid? QueueEntryId { get; }

        public string Title => Track.Title;

        public string ArtistName => string.IsNullOrWhiteSpace(Track.Artist) ? "Unknown artist" : Track.Artist;

        public string AlbumTitle => string.Empty;

        public string AudioStatusText => Track.AudioStatus switch
        {
            TrackAudioStatus.Processing => "Processing",
            TrackAudioStatus.Completed => "Processed",
            TrackAudioStatus.Failed => "Errors",
            _ => "Queued"
        };

        public bool HasAudioError => Track.AudioStatus == TrackAudioStatus.Failed;

        public bool IsQueued => !CanPlay && !HasAudioError;

        public string DurationText =>
            TimeSpan.FromSeconds(Math.Max(0, Track.Duration))
                .ToString(Track.Duration >= 3600 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.CurrentCulture);

        public string AddedDateText => FormatAddedDate(Track.CreatedAt);

        public string? CoverUrl => _coverUrl;

        public bool CanPlay => Track.AudioStatus == TrackAudioStatus.Completed;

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
