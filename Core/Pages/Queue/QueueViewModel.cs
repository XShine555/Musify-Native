using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Musify.Native.Core.PlayBack;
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
                track => track != null ? _playback.RemoveQueueEntryAsync(track) : Task.CompletedTask,
                track => track != null && track.QueueEntryId != null && _playback.CanControlPlayback);
            MoveQueueEntryCommand = new AsyncRelayCommand<QueueEntryMoveRequest>(
                request => request != null ? _playback.MoveQueueEntryAsync(request) : Task.CompletedTask,
                request => request != null && _playback.CanControlPlayback);

            _playback.CommandsChanged += () =>
            {
                RemoveQueueEntryCommand.NotifyCanExecuteChanged();
                MoveQueueEntryCommand.NotifyCanExecuteChanged();
            };

            _playback.PropertyChanged += (_, eventArgs) => OnPlaybackPropertyChanged(eventArgs.PropertyName);
            _playback.Queue.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        }

        public ObservableCollection<TrackViewModel> Items => _playback.Queue;

        public bool IsEmpty => _playback.Queue.Count == 0;

        public TrackViewModel? CurrentTrack => _playback.CurrentTrack;

        public bool HasCurrentTrack => _playback.HasCurrentTrack;

        public bool IsSignedIn => _playback.IsSignedIn;

        public AsyncRelayCommand<TrackViewModel> RemoveQueueEntryCommand { get; }

        public AsyncRelayCommand<QueueEntryMoveRequest> MoveQueueEntryCommand { get; }

        // The coordinator also reports the playback position several times per second, which this page never shows.
        void OnPlaybackPropertyChanged(string? propertyName)
        {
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
