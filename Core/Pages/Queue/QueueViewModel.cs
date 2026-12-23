using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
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
                track => track != null && track.QueueEntryId != null);
            MoveQueueEntryCommand = new AsyncRelayCommand<QueueEntryMoveRequest>(
                (request, cancellationToken) => request != null
                    ? _playBack.MoveQueueEntryAsync(request, cancellationToken)
                    : Task.CompletedTask,
                request => request != null);
            MoveUpcomingCommand = new AsyncRelayCommand<UpcomingMoveRequest>(
                (request, cancellationToken) => request != null
                    ? MoveUpcomingAsync(request, cancellationToken)
                    : Task.CompletedTask,
                request => request != null);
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
                () => ManualCount > 0 && _playBack.HasRemoteQueue);
            ToggleAutoplayCommand = new AsyncRelayCommand(
                _playBack.ToggleAutoplayAsync,
                () => _playBack.IsAutoplayEnabled.HasValue);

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

        public BatchedObservableCollection<object> UpcomingRows { get; } = [];

        public bool IsEmpty => _playBack.Queue.Count == 0;

        public bool HasUpcoming => Upcoming.Count > 0;

        public string UpcomingSummary =>
            UiTextFormatter.Count(ManualCount, UiText.UpcomingSongSingularFormat, UiText.UpcomingSongsFormat);

        public bool IsAutoplayEnabled => _playBack.IsAutoplayEnabled == true;

        public string AutoplayDescription =>
            IsAutoplayEnabled ? UiText.AutoplayEnabledDescription : UiText.AutoplayDisabledDescription;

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

        public AsyncRelayCommand ToggleAutoplayCommand { get; }

        int ManualCount => Upcoming.Count(track => track.QueueSection == PlayBackQueueSection.Manual);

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

        Task PlayNextAsync(TrackViewModel track, CancellationToken cancellationToken) => IsManualEntry(track)
            ? _playBack.MoveQueueEntryNextAsync(track, cancellationToken)
            : _playBack.InsertTrackAsync(track, PlayBackQueuePlacement.Next, cancellationToken);

        Task AddToQueueAsync(TrackViewModel track, CancellationToken cancellationToken) => IsManualEntry(track)
            ? _playBack.MoveQueueEntryToEndAsync(track, cancellationToken)
            : _playBack.InsertTrackAsync(track, PlayBackQueuePlacement.End, cancellationToken);

        static bool IsManualEntry(TrackViewModel track) =>
            track.QueueEntryId.HasValue && track.QueueSection == PlayBackQueueSection.Manual;

        bool CanQueueTrack(TrackViewModel? track) => track != null
            && track.CanPlay
            && _playBack.IsSignedIn
            && _playBack.HasRemoteQueue;

        bool CanQueueCollection(CollectionViewModel? collection) => collection != null
            && _playBack.IsSignedIn
            && _playBack.HasRemoteQueue;

        void RefreshUpcoming()
        {
            var queue = _playBack.Queue;
            var current = _playBack.CurrentTrack;
            var currentIndex = current != null ? queue.IndexOf(current) : -1;
            var hadUpcoming = HasUpcoming;

            Upcoming.Reconcile(queue.Skip(currentIndex + 1).ToArray());
            UpcomingRows.Reconcile(BuildUpcomingRows());
            OnPropertyChanged(nameof(UpcomingSummary));
            ClearUpcomingCommand.NotifyCanExecuteChanged();

            if (hadUpcoming != HasUpcoming)
                OnPropertyChanged(nameof(HasUpcoming));
        }

        List<object> BuildUpcomingRows()
        {
            var rows = new List<object>(Upcoming.Count + 3);
            var section = PlayBackQueueSection.Unknown;

            foreach (var track in Upcoming)
            {
                var trackSection = track.QueueSection == PlayBackQueueSection.Unknown
                    ? PlayBackQueueSection.Context
                    : track.QueueSection;

                if (trackSection != section)
                {
                    section = trackSection;
                    rows.Add(CreateHeader(section));
                }

                rows.Add(track);
            }

            if (section != PlayBackQueueSection.Autoplay && _playBack.IsAutoplayEnabled.HasValue)
                rows.Add(CreateHeader(PlayBackQueueSection.Autoplay));

            return rows;
        }

        object CreateHeader(PlayBackQueueSection section) => section switch
        {
            PlayBackQueueSection.Manual => new UpcomingSectionHeader(this, section, UiText.NextInQueue),
            PlayBackQueueSection.Context => new UpcomingSectionHeader(this, section, DescribeContext()),
            PlayBackQueueSection.Autoplay => new UpcomingAutoplayHeader(this),
            _ => throw new InvalidOperationException("The queue has an unknown section.")
        };

        string DescribeContext()
        {
            if (!string.IsNullOrEmpty(_playBack.QueueContextTitle))
                return UiTextFormatter.Format(UiText.NextFromFormat, _playBack.QueueContextTitle);

            return _playBack.QueueContext switch
            {
                FavoritesPlayBackContext => UiText.NextFromFavorites,
                LibraryPlayBackContext => UiText.NextFromYourLibrary,
                _ => UiText.NextUp
            };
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
            ToggleAutoplayCommand.NotifyCanExecuteChanged();
        }

        void OnPlayBackPropertyChanged(string? propertyName)
        {
            if (propertyName == nameof(CurrentTrack)
                || propertyName == nameof(PlayBackCoordinator.IsAutoplayEnabled)
                || propertyName == nameof(PlayBackCoordinator.QueueContext)
                || propertyName == nameof(PlayBackCoordinator.QueueContextTitle))
            {
                RefreshUpcoming();
            }

            if (propertyName == nameof(PlayBackCoordinator.IsAutoplayEnabled))
            {
                OnPropertyChanged(nameof(IsAutoplayEnabled));
                OnPropertyChanged(nameof(AutoplayDescription));
                ToggleAutoplayCommand.NotifyCanExecuteChanged();
            }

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
