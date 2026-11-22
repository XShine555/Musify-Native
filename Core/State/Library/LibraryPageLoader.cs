using Musify.Native.Core.Api;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.State.Session;

namespace Musify.Native.Core.State.Library
{
    sealed class LibraryPageLoader(IMusifyApi api)
    {
        public const int PageSize = 50;

        const int MaximumPages = 1000;

        public async Task<LibraryReadResult> LoadLibraryAsync(SessionLease lease)
        {
            var userId = lease.UserId ?? throw new InvalidOperationException("Sign in to load library data.");

            var favoritesTask = TryLoadAsync(
                lease,
                () => FetchAllPagesAsync(
                    lease,
                    (page, size, token) => api.Listening.GetLikedTracksAsync(page, size, token)));
            var ownedTracksTask = TryLoadAsync(
                lease,
                () => api.Tracks.GetUserTracksAsync(userId, 1, PageSize, lease.Token));
            var playlistsTask = TryLoadAsync(
                lease,
                () => FetchAllPagesAsync(
                    lease,
                    (page, size, token) => api.Playlists.GetUserPlaylistsAsync(
                        userId,
                        pageNumber: page,
                        pageSize: size,
                        cancellationToken: token,
                        onlyPublic: false)));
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
                favorites.Error == null ? favorites.Value : null,
                favorites.Error,
                ownedTracks.Value?.Items.Where(track => track.OwnerUserId == userId).ToArray(),
                ownedTracks.Error,
                playlistSummaries?.Summaries,
                playlistSummaries?.Errors ?? [],
                playlists.Error,
                albums.Error == null ? albums.Value : null,
                albums.Error);
        }

        public async Task<LibraryPlaylistReadResult> LoadPlaylistsAsync(SessionLease lease)
        {
            var userId = lease.UserId ?? throw new InvalidOperationException("Sign in to load playlist data.");

            var playlists = await TryLoadAsync(
                lease,
                () => FetchAllPagesAsync(
                    lease,
                    (page, size, token) => api.Playlists.GetUserPlaylistsAsync(
                        userId,
                        pageNumber: page,
                        pageSize: size,
                        cancellationToken: token,
                        onlyPublic: false)));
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

        public async Task<IReadOnlyList<T>> FetchAllPagesAsync<T>(
            SessionLease lease,
            Func<int, int, CancellationToken, Task<Page<T>>> fetch)
        {
            var items = new List<T>();
            for (var pageNumber = 1; pageNumber <= MaximumPages; pageNumber++)
            {
                lease.ThrowIfStale();
                var page = await fetch(pageNumber, PageSize, lease.Token);
                lease.ThrowIfStale();
                if (page.PageNumber != pageNumber)
                    throw new InvalidDataException("The Musify API returned a mismatched page number.");
                if (page.HasNextPage && page.Items.Count == 0)
                    throw new InvalidDataException(
                        "The Musify API returned an empty page that claims to have more results.");

                items.AddRange(page.Items);
                if (!page.HasNextPage)
                    return items;
            }

            throw new InvalidDataException("The Musify API returned more than 1000 pages.");
        }

        public async Task<LibraryPlaylistSummaryResult> LoadPlaylistSummariesAsync(
            SessionLease lease,
            IReadOnlyList<Playlist> playlists)
        {
            var summaries = new List<PlaylistSummary>(playlists.Count);
            var errors = new List<Exception>();
            foreach (var batch in playlists.Chunk(4))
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

        public static Task<LibraryLoadSection<T>> TryLoadAsync<T>(SessionLease lease, Func<Task<T>> operation) =>
            TryLoadCoreAsync(lease, operation);

        static async Task<LibraryLoadSection<T>> TryLoadCoreAsync<T>(SessionLease lease, Func<Task<T>> operation)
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
