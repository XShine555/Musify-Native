using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Api;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Shared;

namespace Musify.Native.Core.ViewModels
{
    public sealed partial class TrackViewModel : ObservableObject
    {
        readonly ITrackActions _actions;

        readonly CoverSource? _cover;

        [ObservableProperty]
        bool _isLiked;

        [ObservableProperty]
        bool _isAlbumTrackSelected;

        [ObservableProperty]
        int _rowNumber;

        public TrackViewModel(Track track, ITrackActions actions, TrackRowOptions options)
        {
            Track = track;
            _actions = actions;
            _cover = options.Cover;
            QueueEntryId = options.QueueEntryId;
            QueueSection = options.QueueSection;
            _isLiked = options.IsLiked;

            PlayCommand = new AsyncRelayCommand(
                cancellationToken => QueueEntryId.HasValue
                    ? _actions.SelectQueueEntryAsync(QueueEntryId.Value, cancellationToken)
                    : _actions.PlayAsync(this, cancellationToken),
                () => CanPlay);
            ToggleLikeCommand = new AsyncRelayCommand(
                cancellationToken => _actions.ToggleLikeAsync(this, cancellationToken));
        }

        public Track Track { get; }

        internal int? ListTrackCount { get; set; }

        public Guid Id => Track.Id;

        public Guid? QueueEntryId { get; }

        public PlayBackQueueSection QueueSection { get; }

        public string Title => Track.Title;

        public string ArtistName => string.IsNullOrWhiteSpace(Track.Artist) ? UiText.UnknownArtist : Track.Artist;

        public string AlbumTitle => string.Empty;

        public string CoauthorsText => Track.CoAuthors.Count > 0
            ? string.Join(", ", Track.CoAuthors.Select(coauthor => coauthor.Name))
            : UiText.NoValue;

        public string AudioStatusText => Track.AudioStatus switch
        {
            TrackAudioStatus.Processing => UiText.Processing,
            TrackAudioStatus.Completed => UiText.Processed,
            TrackAudioStatus.Failed => UiText.Errors,
            _ => UiText.Queued
        };

        public bool HasAudioError => Track.AudioStatus == TrackAudioStatus.Failed;

        public bool IsQueued => !CanPlay && !HasAudioError;

        public string DurationText => DurationFormatter.Clock(Track.Duration);

        public string AddedDateText => Track.CreatedAt.HasValue ? FormatAddedDate(Track.CreatedAt.Value) : UiText.NoValue;

        public CoverSource? Cover => _cover;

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
