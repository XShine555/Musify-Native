using Musify.Native.Core.Models.PlayBack.Contexts;
using Musify.Native.Core.Models.PlayBack.Starts;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Tests.Support
{
    public sealed class InertLibraryPlayBack : ILibraryPlayBack
    {
        public bool CanControlPlayBack => true;

        public bool HasRemoteQueue => false;

        public bool UsesRemoteQueue => false;

        public Task PlayTrackAsync(TrackViewModel track, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task PlayTracksAsync(IReadOnlyList<TrackViewModel> tracks, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task StartRemotePlayBackAsync(
            PlayBackContext context,
            PlayBackStart start,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SelectRemoteQueueEntryAsync(Guid queueEntryId, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }
}
