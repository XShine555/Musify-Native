using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.Localization;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.PlayBack.Queues;
using Musify.Native.Core.PlayBack.Remote;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Queue
{
    public sealed class QueueViewModel : ObservableObject
    {
        readonly PlayBackQueue _queue;

        readonly NowPlaying _nowPlaying;

        readonly RemoteQueueEditor _editor;

        readonly SessionState _session;

        public QueueViewModel(
            PlayBackQueue queue,
            NowPlaying nowPlaying,
            RemoteQueueEditor editor,
            RemotePlayBack remote,
            SessionState session)
        {
            _queue = queue;
            _nowPlaying = nowPlaying;
            _editor = editor;
            _session = session;

            RemoveQueueEntryCommand = new AsyncRelayCommand<TrackViewModel>(
                (track, cancellationToken) => track != null
                    ? _editor.RemoveAsync(track, cancellationToken)
                    : Task.CompletedTask,
                track => track != null && track.QueueEntryId != null);
            MoveQueueEntryCommand = new AsyncRelayCommand<QueueEntryMoveRequest>(
                (request, cancellationToken) => request != null
                    ? _editor.MoveAsync(request, cancellationToken)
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
                    ? _editor.InsertCollectionAsync(collection, PlayBackQueuePlacement.Next, cancellationToken)
                    : Task.CompletedTask,
                CanQueueCollection);
            AddCollectionToQueueCommand = new AsyncRelayCommand<CollectionViewModel>(
                (collection, cancellationToken) => collection != null
                    ? _editor.InsertCollectionAsync(collection, PlayBackQueuePlacement.End, cancellationToken)
                    : Task.CompletedTask,
                CanQueueCollection);
            ClearUpcomingCommand = new AsyncRelayCommand(
                _editor.ClearUpcomingAsync,
                () => ManualCount > 0);
            ToggleAutoplayCommand = new AsyncRelayCommand(
                remote.ToggleAutoplayAsync,
                () => _queue.IsAutoplayEnabled.HasValue);

            _nowPlaying.CommandsChanged += NotifyCommandsChanged;
            _nowPlaying.PropertyChanged += (_, eventArgs) => OnNowPlayingPropertyChanged(eventArgs.PropertyName);
            _queue.PropertyChanged += (_, eventArgs) => OnQueuePropertyChanged(eventArgs.PropertyName);
            _queue.Tracks.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(IsEmpty));
                RefreshUpcoming();
            };
        }

        public ObservableCollection<TrackViewModel> Items => _queue.Tracks;

        public BatchedObservableCollection<TrackViewModel> Upcoming { get; } = [];

        public BatchedObservableCollection<object> UpcomingRows { get; } = [];

        public bool IsEmpty => _queue.Tracks.Count == 0;

        public bool HasUpcoming => Upcoming.Count > 0;

        public string UpcomingSummary =>
            UiTextFormatter.Count(ManualCount, UiText.UpcomingSongSingularFormat, UiText.UpcomingSongsFormat);

        public bool IsAutoplayEnabled => _queue.IsAutoplayEnabled == true;

        public string AutoplayDescription =>
            IsAutoplayEnabled ? UiText.AutoplayEnabledDescription : UiText.AutoplayDisabledDescription;

        public TrackViewModel? CurrentTrack => _nowPlaying.CurrentTrack;

        public bool HasCurrentTrack => _nowPlaying.HasCurrentTrack;

        public bool IsSignedIn => _session.IsSignedIn;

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
                return _editor.MoveToEndAsync(request.Track, cancellationToken);

            var beforeTrack = fromIndex < toIndex ? Upcoming[toIndex + 1] : Upcoming[toIndex];
            if (beforeTrack.QueueEntryId == null)
                return Task.CompletedTask;

            return _editor.MoveAsync(
                new QueueEntryMoveRequest(request.Track.QueueEntryId.Value, beforeTrack.QueueEntryId.Value),
                cancellationToken);
        }

        Task PlayNextAsync(TrackViewModel track, CancellationToken cancellationToken) => IsManualEntry(track)
            ? _editor.MoveNextAsync(track, cancellationToken)
            : _editor.InsertTrackAsync(track, PlayBackQueuePlacement.Next, cancellationToken);

        Task AddToQueueAsync(TrackViewModel track, CancellationToken cancellationToken) => IsManualEntry(track)
            ? _editor.MoveToEndAsync(track, cancellationToken)
            : _editor.InsertTrackAsync(track, PlayBackQueuePlacement.End, cancellationToken);

        static bool IsManualEntry(TrackViewModel track) =>
            track.QueueEntryId.HasValue && track.QueueSection == PlayBackQueueSection.Manual;

        bool CanQueueTrack(TrackViewModel? track) => track != null
            && track.CanPlay
            && _session.IsSignedIn;

        bool CanQueueCollection(CollectionViewModel? collection) => collection != null && _session.IsSignedIn;

        void RefreshUpcoming()
        {
            var queue = _queue.Tracks;
            var current = _nowPlaying.CurrentTrack;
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

            if (section != PlayBackQueueSection.Autoplay && _queue.IsAutoplayEnabled.HasValue)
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
            if (_queue.Context is MixPlayBackContext)
                return UiText.NextFromYourMix;

            if (!string.IsNullOrEmpty(_queue.ContextTitle))
                return UiTextFormatter.Format(UiText.NextFromFormat, _queue.ContextTitle);

            return _queue.Context switch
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

        void OnNowPlayingPropertyChanged(string? propertyName)
        {
            if (propertyName == nameof(CurrentTrack))
                RefreshUpcoming();

            if (propertyName == nameof(CurrentTrack) || propertyName == nameof(HasCurrentTrack))
                OnPropertyChanged(propertyName);
        }

        void OnQueuePropertyChanged(string? propertyName)
        {
            if (propertyName == nameof(PlayBackQueue.IsAutoplayEnabled)
                || propertyName == nameof(PlayBackQueue.Context)
                || propertyName == nameof(PlayBackQueue.ContextTitle))
                RefreshUpcoming();

            if (propertyName != nameof(PlayBackQueue.IsAutoplayEnabled))
                return;

            OnPropertyChanged(nameof(IsAutoplayEnabled));
            OnPropertyChanged(nameof(AutoplayDescription));
            ToggleAutoplayCommand.NotifyCanExecuteChanged();
        }
    }
}
