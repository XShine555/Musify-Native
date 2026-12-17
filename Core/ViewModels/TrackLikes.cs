using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Services.Ui;
using Musify.Native.Core.Session;
using Musify.Native.Core.State.Library;

namespace Musify.Native.Core.ViewModels
{
    public sealed class TrackLikes(
        SessionState session,
        LibraryStore store,
        ILoadingScope loading,
        TrackRowRegistry rows) : ITrackLikes
    {
        public Task ToggleAsync(TrackViewModel track, CancellationToken cancellationToken) =>
            loading.RunAsync(async loadingToken =>
            {
                using var lease = session.Capture(AuthRequirement.Required, loadingToken);
                lease.ThrowIfStale();

                var snapshot = store.Snapshot;
                if (!store.IsCurrentSnapshot(snapshot)
                    || snapshot.AccountId != lease.UserId
                    || snapshot.SessionGeneration != lease.Generation)
                    return;

                var isLiked = await store.ToggleLikeAsync(lease, track.Track);
                lease.ThrowIfStale();
                rows.SetLikeState(track.Id, isLiked);
            }, cancellationToken);
    }
}
