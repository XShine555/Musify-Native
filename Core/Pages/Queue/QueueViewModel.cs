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
            MoveUpcomingCommand = new AsyncRelayCommand<UpcomingMoveRequest>(
                (request, cancellationToken) => request != null
                    ? MoveUpcomingAsync(request, cancellationToken)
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

        public AsyncRelayCommand<UpcomingMoveRequest> MoveUpcomingCommand { get; }

        public AsyncRelayCommand<TrackViewModel> PlayNextCommand { get; }

        public AsyncRelayCommand<TrackViewModel> AddToQueueCommand { get; }

        public AsyncRelayCommand<CollectionViewModel> PlayCollectionNextCommand { get; }

        public AsyncRelayCommand<CollectionViewModel> AddCollectionToQueueCommand { get; }

        public AsyncRelayCommand ClearUpcomingCommand { get; }

        Task MoveUpcomingAsync(UpcomingMoveRequest request, CancellationToken cancellationToken)
        {
            var fromIndex = Upcoming.IndexOf(request.Track);
            var toIndex = Math.Clamp(request.TargetIndex, 0, Upcoming.Count - 1);
            if (fromIndex < 0 || fromIndex == toIndex || request.Track.QueueEntryId == null)
                return Task.CompletedTask;

            if (toIndex == Upcoming.Count - 1)
                return _playBack.MoveQueueEntryToEndAsync(request.Track, cancellationToken);

            var beforeTrack = fromIndex < toIndex ? Upcoming[toIndex + 1] : Upcoming[toIndex];
            if (beforeTrack.QueueEntryId == null)
                return Task.CompletedTask;

            return _playBack.MoveQueueEntryAsync(
                new QueueEntryMoveRequest(request.Track.QueueEntryId.Value, beforeTrack.QueueEntryId.Value),
                cancellationToken);
        }

        Task PlayNextAsync(TrackViewModel track, CancellationToken cancellationToken) => track.QueueEntryId != null
            ? _playBack.MoveQueueEntryNextAsync(track, cancellationToken)
            : _playBack.InsertTracksAsync([track], PlayBackQueuePlacement.Next, cancellationToken);

        Task AddToQueueAsync(TrackViewModel track, CancellationToken cancellationToken) => track.QueueEntryId != null
            ? _playBack.MoveQueueEntryToEndAsync(track, cancellationToken)
            : _playBack.InsertTracksAsync([track], PlayBackQueuePlacement.End, cancellationToken);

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
            MoveUpcomingCommand.NotifyCanExecuteChanged();
            PlayNextCommand.NotifyCanExecuteChanged();
            AddToQueueCommand.NotifyCanExecuteChanged();
            PlayCollectionNextCommand.NotifyCanExecuteChanged();
            AddCollectionToQueueCommand.NotifyCanExecuteChanged();
            ClearUpcomingCommand.NotifyCanExecuteChanged();
        }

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
