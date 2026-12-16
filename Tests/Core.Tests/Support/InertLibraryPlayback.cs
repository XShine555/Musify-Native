using Musify.Native.Core.Models.Playback.Contexts;
using Musify.Native.Core.Models.Playback.Starts;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class InertLibraryPlayback : ILibraryPlayback
    {
        public bool CanControlPlayback => true;

        public bool HasRemoteQueue => false;

        public bool UsesRemoteQueue => false;

        public Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task PlayTracksAsync(IReadOnlyList<TrackViewModel> tracks, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task StartRemotePlaybackAsync(
            PlaybackContext context,
            PlaybackStart start,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SelectRemoteQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
