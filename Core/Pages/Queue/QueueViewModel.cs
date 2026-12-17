using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Queue
{
    public sealed class QueueViewModel : ObservableObject
    {
        readonly PlayBackCoordinator _playBack;

        public QueueViewModel(PlayBackCoordinator playBack)
        {
            _playBack = playBack;

            RemoveQueueEntryCommand = new AsyncRelayCommand<TrackViewModel>(
                (track, cancellationToken) => track != null
                    ? _playBack.RemoveQueueEntryAsync(track, cancellationToken)
                    : Task.CompletedTask,
                track => track != null && track.QueueEntryId != null && _playBack.CanControlPlayBack);
            MoveQueueEntryCommand = new AsyncRelayCommand<QueueEntryMoveRequest>(
                (request, cancellationToken) => request != null
                    ? _playBack.MoveQueueEntryAsync(request, cancellationToken)
                    : Task.CompletedTask,
                request => request != null && _playBack.CanControlPlayBack);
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
                    ? _playBack.InsertCollectionAsync(collection, PlayBackQueuePlacement.Next, cancellationToken)
                    : Task.CompletedTask,
                CanQueueCollection);
            AddCollectionToQueueCommand = new AsyncRelayCommand<CollectionViewModel>(
                (collection, cancellationToken) => collection != null
                    ? _playBack.InsertCollectionAsync(collection, PlayBackQueuePlacement.End, cancellationToken)
                    : Task.CompletedTask,
                CanQueueCollection);
            ClearUpcomingCommand = new AsyncRelayCommand(
                _playBack.ClearUpcomingQueueAsync,
                () => HasUpcoming && _playBack.HasRemoteQueue && _playBack.CanControlPlayBack);

            _playBack.CommandsChanged += NotifyCommandsChanged;
            _playBack.PropertyChanged += (_, eventArgs) => OnPlayBackPropertyChanged(eventArgs.PropertyName);
            _playBack.Queue.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(IsEmpty));
                RefreshUpcoming();
            };
        }

        public ObservableCollection<TrackViewModel> Items => _playBack.Queue;

        // The queue panels list what plays after the current entry, as the web queue does.
        public BatchedObservableCollection<TrackViewModel> Upcoming { get; } = [];

        public bool IsEmpty => _playBack.Queue.Count == 0;

        public bool HasUpcoming => Upcoming.Count > 0;

        public string UpcomingSummary =>
            UiTextFormatter.Count(Upcoming.Count, UiText.UpcomingSongSingularFormat, UiText.UpcomingSongsFormat);

        public TrackViewModel? CurrentTrack => _playBack.CurrentTrack;

        public bool HasCurrentTrack => _playBack.HasCurrentTrack;

        public bool IsSignedIn => _playBack.IsSignedIn;

        public AsyncRelayCommand<TrackViewModel> RemoveQueueEntryCommand { get; }

        public AsyncRelayCommand<QueueEntryMoveRequest> MoveQueueEntryCommand { get; }

        public AsyncRelayCommand<TrackViewModel> PlayNextCommand { get; }

        public AsyncRelayCommand<TrackViewModel> AddToQueueCommand { get; }

        public AsyncRelayCommand<CollectionViewModel> PlayCollectionNextCommand { get; }

        public AsyncRelayCommand<CollectionViewModel> AddCollectionToQueueCommand { get; }

        public AsyncRelayCommand ClearUpcomingCommand { get; }

        Task PlayNextAsync(TrackViewModel track, CancellationToken cancellationToken) => track.QueueEntryId != null
            ? _playBack.MoveQueueEntryNextAsync(track, cancellationToken)
            : _playBack.InsertTracksAsync([track], PlayBackQueuePlacement.Next, cancellationToken);

        Task AddToQueueAsync(TrackViewModel track, CancellationToken cancellationToken) => track.QueueEntryId != null
            ? _playBack.MoveQueueEntryToEndAsync(track, cancellationToken)
            : _playBack.InsertTracksAsync([track], PlayBackQueuePlacement.End, cancellationToken);

        // A queued row is reordered, which needs control of playback. Any other row is inserted.
        bool CanQueueTrack(TrackViewModel? track) => track != null
            && track.CanPlay
            && _playBack.IsSignedIn
            && _playBack.HasRemoteQueue
            && (track.QueueEntryId == null || _playBack.CanControlPlayBack);

        bool CanQueueCollection(CollectionViewModel? collection) => collection != null
            && _playBack.IsSignedIn
            && _playBack.HasRemoteQueue;

        void RefreshUpcoming()
        {
            var queue = _playBack.Queue;
            var current = _playBack.CurrentTrack;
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
        void OnPlayBackPropertyChanged(string? propertyName)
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
