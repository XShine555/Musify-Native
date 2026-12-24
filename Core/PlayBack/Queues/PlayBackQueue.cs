using CommunityToolkit.Mvvm.ComponentModel;
using Musify.Native.Core.Models.PlayBack;
using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Shared;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.PlayBack.Queues
{
    public sealed partial class PlayBackQueue : ObservableObject
    {
        int _currentIndex = -1;

        public BatchedObservableCollection<TrackViewModel> Tracks { get; } = [];

        public TrackViewModel? Current => TrackAt(_currentIndex);

        public TrackViewModel? Upcoming => _currentIndex < 0 ? null : TrackAt(_currentIndex + 1);

        [ObservableProperty]
        public partial PlayBackContext? Context { get; private set; }

        [ObservableProperty]
        public partial string? ContextTitle { get; private set; }

        [ObservableProperty]
        public partial bool? IsAutoplayEnabled { get; private set; }

        [ObservableProperty]
        public partial bool IsShuffle { get; private set; }

        [ObservableProperty]
        public partial bool IsRepeat { get; private set; }

        public void ShowSingle(TrackViewModel track)
        {
            _currentIndex = 0;
            Tracks.ReplaceAll([track]);
        }

        public void ShowSnapshot(IReadOnlyList<TrackViewModel> tracks, PlayBackSnapshot snapshot)
        {
            Context = snapshot.State.Context;
            ContextTitle = snapshot.ContextTitle;
            IsAutoplayEnabled = snapshot.State.IsAutoplayEnabled;

            var hasKeptRows = tracks.Intersect(Tracks, ReferenceEqualityComparer.Instance).Any();
            if (hasKeptRows)
                Tracks.Reconcile(tracks);
            else
                Tracks.ReplaceAll(tracks);

            var currentEntryId = snapshot.State.CurrentEntryId;
            _currentIndex = currentEntryId.HasValue ? IndexOf(currentEntryId.Value) : -1;
        }

        public void ShowSettings(PlayBackState state)
        {
            IsShuffle = state.Shuffle;
            IsRepeat = IsRepeating(state.Repeat);
        }

        public void Clear()
        {
            Context = null;
            ContextTitle = null;
            IsAutoplayEnabled = null;
            IsShuffle = false;
            IsRepeat = false;
            _currentIndex = -1;
            Tracks.Clear();
        }

        public TrackViewModel? Find(Guid entryId) => TrackAt(IndexOf(entryId));

        int IndexOf(Guid entryId)
        {
            for (var index = 0; index < Tracks.Count; index++)
            {
                if (Tracks[index].QueueEntryId == entryId)
                    return index;
            }

            return -1;
        }

        static bool IsRepeating(PlayBackRepeatMode mode) => mode switch
        {
            PlayBackRepeatMode.Off => false,
            PlayBackRepeatMode.Track => true,
            PlayBackRepeatMode.Context => true,
            _ => throw new InvalidDataException("The playback state has an unknown repeat mode.")
        };

        TrackViewModel? TrackAt(int index) => index >= 0 && index < Tracks.Count ? Tracks[index] : null;
    }
}
