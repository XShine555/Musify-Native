using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;
using Musify.Native.Core.Session;
using Musify.Native.Core.Shared;
using Musify.Native.Core.State.Library;
using Musify.Native.Core.ViewModels;

namespace Musify.Native.Core.Pages.Library
{
    public sealed class CollectionTracksLoader(IMusifyApi api, LibraryStore store, LibraryProjection projection)
    {
        public event Action<CollectionViewModel>? TracksChanged;

        public async Task LoadAsync(CollectionViewModel collection, SessionLease lease)
        {
            using var pending = collection.TracksLoad.Begin(hasContent: collection.Tracks.Count > 0);

            var mix = collection.Mix;
            if (mix != null)
            {
                var loadedMix = await api.Listening.GetMixAsync(mix.Id, lease.Token);
                Show(collection, MixTracks.Resolve(loadedMix.Items, store.Snapshot), lease);
                return;
            }

            var fetchPage = CreatePageFetcher(collection);
            if (fetchPage == null)
            {
                Show(collection, [], lease);
                return;
            }

            var firstPage = await PageCollector.FetchFirstPageAsync(fetchPage, lease.Token);
            if (!firstPage.HasNextPage || collection.Tracks.Count > 0)
            {
                Show(collection, await PageCollector.CollectRemainingAsync(firstPage, fetchPage, lease.Token), lease);
                return;
            }

            Show(collection, firstPage.Items, lease);
            pending.Dispose();
            Show(collection, await PageCollector.CollectRemainingAsync(firstPage, fetchPage, lease.Token), lease);
        }

        Func<int, int, CancellationToken, Task<Page<Track>>>? CreatePageFetcher(CollectionViewModel collection)
        {
            var playlist = collection.Playlist;
            if (playlist != null)
                return (pageNumber, pageSize, token) =>
                    api.Playlists.GetPlaylistTracksAsync(playlist.Id, pageNumber, pageSize, token);

            var album = collection.Album;
            if (album != null)
                return (pageNumber, pageSize, token) =>
                    api.Albums.GetAlbumTracksAsync(album.Id, pageNumber, pageSize, token);

            return null;
        }

        void Show(CollectionViewModel collection, IReadOnlyList<Track> tracks, SessionLease lease)
        {
            lease.ThrowIfStale();
            collection.Tracks.Reconcile(projection.ProjectTracks(collection.Tracks, tracks, store.Snapshot));
            TracksChanged?.Invoke(collection);
        }
    }
}
