using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.PlayBack;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Features.Queue
{
    /// <summary>The playback queue and its reorder and remove commands, backed by the playback coordinator.</summary>
    public sealed class QueueViewModel : ObservableObject
    {
        readonly PlaybackCoordinator _playback;

        public QueueViewModel(PlaybackCoordinator playback)
        {
            _playback = playback;

            RemoveQueueEntryCommand = new AsyncParameterCommand<TrackViewModel>(
                track => _playback.RemoveQueueEntryAsync(track),
                track => track.QueueEntryId != null && _playback.CanControlPlayback);
            MoveQueueEntryCommand = new AsyncParameterCommand<QueueEntryMoveRequest>(
                request => _playback.MoveQueueEntryAsync(request),
                _ => _playback.CanControlPlayback);

            _playback.CommandsChanged += () =>
            {
                RemoveQueueEntryCommand.NotifyCanExecuteChanged();
                MoveQueueEntryCommand.NotifyCanExecuteChanged();
            };

            _playback.PropertyChanged += (_, eventArgs) => OnPropertyChanged(eventArgs.PropertyName);
            _playback.Queue.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        }

        /// <summary>Queue entries, kept in sync with the coordinator's queue collection.</summary>
        public ObservableCollection<TrackViewModel> Items => _playback.Queue;

        public bool IsEmpty => _playback.Queue.Count == 0;

        public TrackViewModel? CurrentTrack => _playback.CurrentTrack;

        public bool HasCurrentTrack => _playback.HasCurrentTrack;

        public bool IsSignedIn => _playback.IsSignedIn;

        public AsyncParameterCommand<TrackViewModel> RemoveQueueEntryCommand { get; }

        public AsyncParameterCommand<QueueEntryMoveRequest> MoveQueueEntryCommand { get; }
    }
}
