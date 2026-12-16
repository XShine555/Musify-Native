using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.Playback;
using Musify.Native.Core.Playback;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Queue
{
    public sealed class QueueViewModel : ObservableObject
    {
        readonly PlaybackCoordinator _playback;

        public QueueViewModel(PlaybackCoordinator playback)
        {
            _playback = playback;

            RemoveQueueEntryCommand = new AsyncRelayCommand<TrackViewModel>(
                (track, cancellationToken) => track != null
                    ? _playback.RemoveQueueEntryAsync(track, cancellationToken)
                    : Task.CompletedTask,
                track => track != null && track.QueueEntryId != null && _playback.CanControlPlayback);
            MoveQueueEntryCommand = new AsyncRelayCommand<QueueEntryMoveRequest>(
                (request, cancellationToken) => request != null
                    ? _playback.MoveQueueEntryAsync(request, cancellationToken)
                    : Task.CompletedTask,
                request => request != null && _playback.CanControlPlayback);
            PlayNextCommand = new AsyncRelayCommand<TrackViewModel>(
                (track, cancellationToken) => track != null
                    ? PlayNextAsync(track, cancellationToken)
                    : Task.CompletedTask,
                CanQueueTrack);
            AddToQueueCommand = new AsyncRelayCommand<TrackViewModel>(
                (track, cancellationToken) => track != null
                    ? AddToQueueAsync(track, cancellationToken)
                    : Task.CompletedTask,
                CanQueueTrack);
            PlayCollectionNextCommand = new AsyncRelayCommand<CollectionViewModel>(
                (collection, cancellationToken) => collection != null
                    ? _playback.InsertCollectionAsync(collection, PlaybackQueuePlacement.Next, cancellationToken)
                    : Task.CompletedTask,
                CanQueueCollection);
            AddCollectionToQueueCommand = new AsyncRelayCommand<CollectionViewModel>(
                (collection, cancellationToken) => collection != null
                    ? _playback.InsertCollectionAsync(collection, PlaybackQueuePlacement.End, cancellationToken)
                    : Task.CompletedTask,
                CanQueueCollection);
            ClearUpcomingCommand = new AsyncRelayCommand(
                _playback.ClearUpcomingQueueAsync,
                () => HasUpcoming && _playback.HasRemoteQueue && _playback.CanControlPlayback);

            _playback.CommandsChanged += NotifyCommandsChanged;
            _playback.PropertyChanged += (_, eventArgs) => OnPlaybackPropertyChanged(eventArgs.PropertyName);
            _playback.Queue.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(IsEmpty));
                RefreshUpcoming();
            };
        }

        public ObservableCollection<TrackViewModel> Items => _playback.Queue;

        // The queue panels list what plays after the current entry, as the web queue does.
        public BatchedObservableCollection<TrackViewModel> Upcoming { get; } = [];

        public bool IsEmpty => _playback.Queue.Count == 0;

        public bool HasUpcoming => Upcoming.Count > 0;

        public string UpcomingSummary =>
            UiTextFormatter.Count(Upcoming.Count, UiText.UpcomingSongSingularFormat, UiText.UpcomingSongsFormat);

        public TrackViewModel? CurrentTrack => _playback.CurrentTrack;

        public bool HasCurrentTrack => _playback.HasCurrentTrack;

        public bool IsSignedIn => _playback.IsSignedIn;

        public AsyncRelayCommand<TrackViewModel> RemoveQueueEntryCommand { get; }

        public AsyncRelayCommand<QueueEntryMoveRequest> MoveQueueEntryCommand { get; }

        public AsyncRelayCommand<TrackViewModel> PlayNextCommand { get; }

        public AsyncRelayCommand<TrackViewModel> AddToQueueCommand { get; }

        public AsyncRelayCommand<CollectionViewModel> PlayCollectionNextCommand { get; }

        public AsyncRelayCommand<CollectionViewModel> AddCollectionToQueueCommand { get; }

        public AsyncRelayCommand ClearUpcomingCommand { get; }

        Task PlayNextAsync(TrackViewModel track, CancellationToken cancellationToken) => track.QueueEntryId != null
            ? _playback.MoveQueueEntryNextAsync(track, cancellationToken)
            : _playback.InsertTracksAsync([track], PlaybackQueuePlacement.Next, cancellationToken);

        Task AddToQueueAsync(TrackViewModel track, CancellationToken cancellationToken) => track.QueueEntryId != null
            ? _playback.MoveQueueEntryToEndAsync(track, cancellationToken)
            : _playback.InsertTracksAsync([track], PlaybackQueuePlacement.End, cancellationToken);

        // A queued row is reordered, which needs control of playback. Any other row is inserted.
        bool CanQueueTrack(TrackViewModel? track) => track != null
            && track.CanPlay
            && _playback.IsSignedIn
            && _playback.HasRemoteQueue
            && (track.QueueEntryId == null || _playback.CanControlPlayback);

        bool CanQueueCollection(CollectionViewModel? collection) => collection != null
            && _playback.IsSignedIn
            && _playback.HasRemoteQueue;

        void RefreshUpcoming()
        {
            var queue = _playback.Queue;
            var current = _playback.CurrentTrack;
            var currentIndex = current != null ? queue.IndexOf(current) : -1;
            var hadUpcoming = HasUpcoming;

            Upcoming.ReplaceAll(queue.Skip(currentIndex + 1));
            OnPropertyChanged(nameof(UpcomingSummary));

            if (hadUpcoming != HasUpcoming)
            {
                OnPropertyChanged(nameof(HasUpcoming));
                ClearUpcomingCommand.NotifyCanExecuteChanged();
            }
        }

        void NotifyCommandsChanged()
        {
            RemoveQueueEntryCommand.NotifyCanExecuteChanged();
            MoveQueueEntryCommand.NotifyCanExecuteChanged();
            PlayNextCommand.NotifyCanExecuteChanged();
            AddToQueueCommand.NotifyCanExecuteChanged();
            PlayCollectionNextCommand.NotifyCanExecuteChanged();
            AddCollectionToQueueCommand.NotifyCanExecuteChanged();
            ClearUpcomingCommand.NotifyCanExecuteChanged();
        }

        // The coordinator also reports the playback position several times per second, which this page never shows.
        void OnPlaybackPropertyChanged(string? propertyName)
        {
            if (propertyName == nameof(CurrentTrack))
                RefreshUpcoming();

            if (string.IsNullOrEmpty(propertyName)
                || propertyName == nameof(CurrentTrack)
                || propertyName == nameof(HasCurrentTrack)
                || propertyName == nameof(IsSignedIn))
            {
                OnPropertyChanged(propertyName);
            }
        }
    }
}
