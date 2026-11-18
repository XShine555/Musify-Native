using Native.Core.Api;
using Native.Core.Models.Playlists;
using Native.Core.Models.Shared;
using Native.Core.State.Session;

namespace Native.Core.State.Library
{
    internal sealed class LibraryPageLoader(MusifyApiClient api)
    {
        public const int PageSize = 50;

        private const int MaximumPages = 1000;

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
                () => FetchAllPagesAsync(
                    lease,
                    (page, size, token) => api.Tracks.GetUserTracksAsync(userId, page, size, token)));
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
            await Task.WhenAll(favoritesTask, ownedTracksTask, playlistsTask, albumsTask).ConfigureAwait(false);
            lease.ThrowIfStale();

            var favorites = await favoritesTask.ConfigureAwait(false);
            var ownedTracks = await ownedTracksTask.ConfigureAwait(false);
            var playlists = await playlistsTask.ConfigureAwait(false);
            var albums = await albumsTask.ConfigureAwait(false);

            LibraryPlaylistSummaryResult? playlistSummaries = null;
            if (playlists.Error is null)
            {
                playlistSummaries = await LoadPlaylistSummariesAsync(lease, playlists.Value!).ConfigureAwait(false);
                lease.ThrowIfStale();
            }

            return new LibraryReadResult(
                favorites.Error is null ? favorites.Value : null,
                favorites.Error,
                ownedTracks.Error is null ? ownedTracks.Value!.Where(track => track.OwnerUserId == userId).ToArray() : null,
                ownedTracks.Error,
                playlistSummaries?.Summaries,
                playlistSummaries?.Errors ?? [],
                playlists.Error,
                albums.Error is null ? albums.Value : null,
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
                        onlyPublic: false))).ConfigureAwait(false);
            lease.ThrowIfStale();
            if (playlists.Error is not null)
                return new LibraryPlaylistReadResult(null, false, playlists.Error);

            var summaries = await LoadPlaylistSummariesAsync(lease, playlists.Value!).ConfigureAwait(false);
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
                var page = await fetch(pageNumber, PageSize, lease.Token).ConfigureAwait(false);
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
                var results = await Task.WhenAll(batch.Select(LoadPlaylistSummaryAsync)).ConfigureAwait(false);
                lease.ThrowIfStale();

                foreach (var result in results)
                {
                    if (result.Summary is not null)
                        summaries.Add(result.Summary);
                    if (result.Error is not null)
                        errors.Add(result.Error);
                }
            }

            return new LibraryPlaylistSummaryResult(summaries, errors);

            async Task<PlaylistSummaryItem> LoadPlaylistSummaryAsync(Playlist playlist)
            {
                try
                {
                    lease.ThrowIfStale();
                    var page = await api.Playlists.GetPlaylistTracksAsync(
                        playlist.Id,
                        1,
                        1,
                        lease.Token).ConfigureAwait(false);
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

        private static async Task<LibraryLoadSection<T>> TryLoadCoreAsync<T>(SessionLease lease, Func<Task<T>> operation)
        {
            try
            {
                lease.ThrowIfStale();
                var value = await operation().ConfigureAwait(false);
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

        private sealed record PlaylistSummaryItem(PlaylistSummary? Summary, Exception? Error);
    }
}
