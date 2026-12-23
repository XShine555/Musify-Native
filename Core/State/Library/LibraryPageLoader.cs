using Musify.Native.Core.Api;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Errors;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.State.Library
{
    sealed class LibraryPageLoader(IMusifyApi api)
    {
        const int MaximumConcurrentSummaries = 4;

        public async Task<LibraryReadResult> LoadLibraryAsync(SessionLease lease)
        {
            var userId = lease.UserId ?? throw new SignInRequiredException();

            var favoritesTask = TryLoadAsync(
                lease,
                () => FetchAllPagesAsync(
                    lease,
                    (page, size, token) => api.Listening.GetLikedTracksAsync(page, size, token)));
            var ownedTracksTask = TryLoadAsync(
                lease,
                () => api.Tracks.GetUserTracksAsync(userId, 1, MusifyApiHttp.DefaultPageSize, lease.Token));
            var playlistsTask = LoadAllPlaylistsAsync(lease, userId);
            var albumsTask = TryLoadAsync(
                lease,
                () => FetchAllPagesAsync(
                    lease,
                    (page, size, token) => api.Albums.GetUserAlbumsAsync(userId, page, size, token)));
            await Task.WhenAll(favoritesTask, ownedTracksTask, playlistsTask, albumsTask);
            lease.ThrowIfStale();

            var favorites = await favoritesTask;
            var ownedTracks = await ownedTracksTask;
            var playlists = await playlistsTask;
            var albums = await albumsTask;

            LibraryPlaylistSummaryResult? playlistSummaries = null;
            if (playlists.Error == null)
            {
                playlistSummaries = await LoadPlaylistSummariesAsync(lease, playlists.RequireValue());
                lease.ThrowIfStale();
            }

            return new LibraryReadResult(
                favorites.Value,
                favorites.Error,
                ownedTracks.Value?.Items.Where(track => track.OwnerUserId == userId).ToArray(),
                ownedTracks.Error,
                playlistSummaries?.Summaries,
                playlistSummaries?.Errors ?? [],
                playlists.Error,
                albums.Value,
                albums.Error);
        }

        public async Task<LibraryPlaylistReadResult> LoadPlaylistsAsync(SessionLease lease)
        {
            var userId = lease.UserId ?? throw new SignInRequiredException();

            var playlists = await LoadAllPlaylistsAsync(lease, userId);
            lease.ThrowIfStale();
            if (playlists.Error != null)
                return new LibraryPlaylistReadResult(null, false, playlists.Error);

            var summaries = await LoadPlaylistSummariesAsync(lease, playlists.RequireValue());
            lease.ThrowIfStale();

            var error = summaries.Errors.Count == 0
                ? null
                : new AggregateException("Some playlist details could not be loaded.", summaries.Errors);

            return new LibraryPlaylistReadResult(summaries.Summaries, true, error);
        }

        public Task<IReadOnlyList<T>> FetchAllPagesAsync<T>(
            SessionLease lease,
            Func<int, int, CancellationToken, Task<Page<T>>> fetch) =>
            PageCollector.CollectAllAsync(
                async (pageNumber, pageSize, cancellationToken) =>
                {
                    lease.ThrowIfStale();
                    var page = await fetch(pageNumber, pageSize, cancellationToken);
                    lease.ThrowIfStale();

                    return page;
                },
                lease.Token);

        async Task<LibraryPlaylistSummaryResult> LoadPlaylistSummariesAsync(
            SessionLease lease,
            IReadOnlyList<Playlist> playlists)
        {
            var summaries = new List<PlaylistSummary>(playlists.Count);
            var errors = new List<Exception>();
            foreach (var batch in playlists.Chunk(MaximumConcurrentSummaries))
            {
                lease.ThrowIfStale();
                var results = await Task.WhenAll(batch.Select(LoadPlaylistSummaryAsync));
                lease.ThrowIfStale();

                foreach (var result in results)
                {
                    if (result.Summary != null)
                        summaries.Add(result.Summary);
                    if (result.Error != null)
                        errors.Add(result.Error);
                }
            }

            return new LibraryPlaylistSummaryResult(summaries, errors);

            async Task<PlaylistSummaryItem> LoadPlaylistSummaryAsync(Playlist playlist)
            {
                if (playlist.TrackCount.HasValue && playlist.TrackCount.Value >= 0)
                    return new PlaylistSummaryItem(new PlaylistSummary(playlist, playlist.TrackCount.Value), null);

                try
                {
                    lease.ThrowIfStale();
                    var page = await api.Playlists.GetPlaylistTracksAsync(
                        playlist.Id,
                        1,
                        1,
                        lease.Token);
                    lease.ThrowIfStale();

                    if (page.TotalItemCount < 0)
                        throw new InvalidDataException("The Musify API returned an invalid playlist song count.");

                    return new PlaylistSummaryItem(new PlaylistSummary(playlist, page.TotalItemCount), null);
                }
                catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception error)
                {
                    lease.ThrowIfStale();
                    return new PlaylistSummaryItem(null, error);
                }
            }
        }

        Task<LibraryLoadSection<IReadOnlyList<Playlist>>> LoadAllPlaylistsAsync(SessionLease lease, string userId) =>
            TryLoadAsync(
                lease,
                () => FetchAllPagesAsync(
                    lease,
                    (page, size, token) => api.Playlists.GetUserPlaylistsAsync(
                        userId,
                        onlyPublic: false,
                        page,
                        size,
                        token)));

        static async Task<LibraryLoadSection<T>> TryLoadAsync<T>(SessionLease lease, Func<Task<T>> operation)
        {
            try
            {
                lease.ThrowIfStale();
                var value = await operation();
                lease.ThrowIfStale();

                return new LibraryLoadSection<T>(value, null);
            }
            catch (OperationCanceledException) when (lease.Token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                lease.ThrowIfStale();
                return new LibraryLoadSection<T>(default, error);
            }
        }

        sealed record PlaylistSummaryItem(PlaylistSummary? Summary, Exception? Error);
    }
}
