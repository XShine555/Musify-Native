using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Native.Models;

namespace Native.Services
{
    public sealed class MusifyApiClient
    {
        private const int DefaultPageSize = 50;
        private readonly HttpClient _httpClient;
        private readonly IAccessTokenProvider? _tokenProvider;
        private static readonly HttpClient StorageHttpClient = new();

        public MusifyApiClient(HttpClient httpClient, MusifyApiOptions options, IAccessTokenProvider? tokenProvider = null)
        {
            _httpClient = httpClient;
            _httpClient.BaseAddress = options.BaseAddress;
            _tokenProvider = tokenProvider;
        }

        public Uri BaseAddress => _httpClient.BaseAddress!;

        public Uri GetTrackCoverUri(Guid trackId, string size = "medium") =>
            new(BaseAddress, $"tracks/{trackId:D}/cover?size={Uri.EscapeDataString(size)}");

        public Uri GetAlbumCoverUri(Guid albumId, string size = "medium") =>
            new(BaseAddress, $"albums/{albumId:D}/cover?size={Uri.EscapeDataString(size)}");

        public Uri GetPlaylistCoverUri(Guid playlistId, string size = "medium") =>
            new(BaseAddress, $"playlists/{playlistId:D}/cover?size={Uri.EscapeDataString(size)}");

        public async Task<Page<Track>> SearchTracksAsync(string? name, string? genre = null, int pageNumber = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
        {
            var path = $"tracks?{BuildQuery(("name", name), ("genre", genre), ("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}";
            var result = await GetAsync<TrackSearchPage>(path, authenticated: false, cancellationToken);
            return new Page<Track>(result.Items.Select(item => item.Track).ToArray(), result.PageNumber, result.PageSize, result.PageCount, result.TotalItemCount, result.HasPreviousPage, result.HasNextPage);
        }

        public Task<Track> GetTrackAsync(Guid trackId, CancellationToken cancellationToken = default) =>
            GetAsync<Track>($"tracks/{trackId:D}", authenticated: false, cancellationToken);

        public Task<Page<Track>> GetUserTracksAsync(string userId, int pageNumber = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default) =>
            GetAsync<Page<Track>>($"tracks/users/{Uri.EscapeDataString(userId)}?{BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

        public Task<IReadOnlyList<Track>> GetListeningHistoryAsync(string userId, CancellationToken cancellationToken = default) =>
            GetAsync<IReadOnlyList<Track>>($"users/{Uri.EscapeDataString(userId)}/listening-history", authenticated: false, cancellationToken);

        public Task<ListeningStats> GetListeningStatsAsync(string userId, CancellationToken cancellationToken = default) =>
            GetAsync<ListeningStats>($"users/{Uri.EscapeDataString(userId)}/listening-stats", authenticated: false, cancellationToken);

        public Task<Page<UserSummary>> SearchUsersAsync(string? usernameSearch, int pageNumber = 1, int pageSize = 24, CancellationToken cancellationToken = default) =>
            GetAsync<Page<UserSummary>>($"users?{BuildQuery(("usernameSearch", usernameSearch), ("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

        public Task<User> GetUserAsync(string userId, CancellationToken cancellationToken = default) =>
            GetAsync<User>($"users/{Uri.EscapeDataString(userId)}", authenticated: false, cancellationToken);

        public Task<UserProfile> GetUserProfileAsync(string userId, CancellationToken cancellationToken = default) =>
            GetAsync<UserProfile>($"users/{Uri.EscapeDataString(userId)}/profile", authenticated: false, cancellationToken);

        public Task<Page<UserSummary>> GetFollowersAsync(string userId, int pageNumber = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
            GetAsync<Page<UserSummary>>($"users/{Uri.EscapeDataString(userId)}/followers?{BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

        public Task<Page<UserSummary>> GetFollowingAsync(string userId, int pageNumber = 1, int pageSize = 20, CancellationToken cancellationToken = default) =>
            GetAsync<Page<UserSummary>>($"users/{Uri.EscapeDataString(userId)}/following?{BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

        public Task<bool> IsFollowingAsync(string userId, CancellationToken cancellationToken = default) =>
            GetAsync<bool>($"users/{Uri.EscapeDataString(userId)}/is-following", authenticated: true, cancellationToken);

        public Task FollowUserAsync(string userId, CancellationToken cancellationToken = default) =>
            SendNoContentAsync(HttpMethod.Post, $"users/{Uri.EscapeDataString(userId)}/follow", authenticated: true, cancellationToken);

        public Task UnfollowUserAsync(string userId, CancellationToken cancellationToken = default) =>
            DeleteAsync($"users/{Uri.EscapeDataString(userId)}/follow", authenticated: true, cancellationToken);

        public Task<Track> GetLastListenedTrackAsync(string userId, CancellationToken cancellationToken = default) =>
            GetAsync<Track>($"users/{Uri.EscapeDataString(userId)}/last-listened-track", authenticated: false, cancellationToken);

        public Task<IReadOnlyList<Album>> GetRecentlyListenedAlbumsAsync(int limit = 12, CancellationToken cancellationToken = default) =>
            GetAsync<IReadOnlyList<Album>>($"albums/recent?{BuildQuery(("limit", limit.ToString()))}", authenticated: true, cancellationToken);

        public Task<IReadOnlyList<AvailableGenre>> GetAvailableGenresAsync(CancellationToken cancellationToken = default) =>
            GetAsync<IReadOnlyList<AvailableGenre>>("genres/available", authenticated: false, cancellationToken);

        public Task<IReadOnlyList<PopulatedGenre>> GetPopulatedGenresAsync(CancellationToken cancellationToken = default) =>
            GetAsync<IReadOnlyList<PopulatedGenre>>("genres", authenticated: false, cancellationToken);

        public async Task RecordListeningProgressAsync(Guid listenId, double playedSeconds, CancellationToken cancellationToken = default)
        {
            using var response = await SendJsonAsync(HttpMethod.Put, $"tracks/listens/{listenId:D}/progress", new ListeningProgressRequest(playedSeconds), authenticated: true, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        public Task<Page<Track>> GetLikedTracksAsync(int pageNumber = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default) =>
            GetAsync<Page<Track>>($"likes?{BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: true, cancellationToken);

        public Task<bool> ToggleLikeAsync(Guid trackId, CancellationToken cancellationToken = default) =>
            PostAsync<bool>("likes/toggle", new ToggleLikeRequest(trackId), authenticated: true, cancellationToken);

        public async Task<Page<Album>> SearchAlbumsAsync(string? title, int pageNumber = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
        {
            var result = await GetAsync<AlbumSearchPage>($"albums?{BuildQuery(("title", title), ("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);
            return new Page<Album>(result.Items.Select(item => item.Album).ToArray(), result.PageNumber, result.PageSize, result.PageCount, result.TotalItemCount, result.HasPreviousPage, result.HasNextPage);
        }

        public Task<Page<Album>> GetUserAlbumsAsync(string userId, int pageNumber = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default) =>
            GetAsync<Page<Album>>($"albums/users/{Uri.EscapeDataString(userId)}?{BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

        public Task<Page<Track>> GetAlbumTracksAsync(Guid albumId, int pageNumber = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default) =>
            GetAsync<Page<Track>>($"albums/{albumId:D}/tracks?{BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

        public Task<Page<Playlist>> GetUserPlaylistsAsync(string userId, bool onlyPublic = false, int pageNumber = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default) =>
            GetAsync<Page<Playlist>>($"playlists/users/{Uri.EscapeDataString(userId)}?{BuildQuery(("onlyPublic", onlyPublic ? "true" : null), ("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

        public Task<Playlist> GetPlaylistAsync(Guid playlistId, CancellationToken cancellationToken = default) =>
            GetAsync<Playlist>($"playlists/{playlistId:D}", authenticated: false, cancellationToken);

        public Task<IReadOnlyList<Mix>> GetMixesAsync(CancellationToken cancellationToken = default) =>
            GetAsync<IReadOnlyList<Mix>>("mixes", authenticated: true, cancellationToken);

        public Task<Mix> GetMixAsync(Guid mixId, CancellationToken cancellationToken = default) =>
            GetAsync<Mix>($"mixes/{mixId:D}", authenticated: true, cancellationToken);

        public Task<Page<Track>> GetPlaylistTracksAsync(Guid playlistId, int pageNumber = 1, int pageSize = DefaultPageSize, CancellationToken cancellationToken = default) =>
            GetAsync<Page<Track>>($"playlists/{playlistId:D}/tracks?{BuildQuery(("pageNumber", pageNumber.ToString()), ("pageSize", pageSize.ToString()))}", authenticated: false, cancellationToken);

        public async Task<TrackStream> GetTrackStreamAsync(Guid trackId, CancellationToken cancellationToken = default)
        {
            var stream = await GetAsync<TrackStream>($"tracks/{trackId:D}/stream", authenticated: false, cancellationToken);
            if (stream.ManifestUrl == null ||
                (stream.ManifestUrl.Scheme != Uri.UriSchemeHttp && stream.ManifestUrl.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(stream.ManifestUrl.UserInfo) ||
                !string.IsNullOrEmpty(stream.ManifestUrl.Fragment) ||
                string.IsNullOrWhiteSpace(stream.Ticket) ||
                stream.ExpiresInSeconds <= 0 ||
                (stream.PreviewDurationSeconds.HasValue && stream.PreviewDurationSeconds.Value <= 0))
            {
                throw new InvalidDataException("The Musify API returned invalid stream access details.");
            }

            return stream;
        }

        public async Task<UploadReservation> ReservePlaylistPictureAsync(PictureUploadRequest request, CancellationToken cancellationToken = default) =>
            await PostAsync<UploadReservation>("playlists/upload-picture", request, authenticated: true, cancellationToken);

        public async Task<UploadReservation> ReserveTrackPictureAsync(PictureUploadRequest request, CancellationToken cancellationToken = default) =>
            await PostAsync<UploadReservation>("tracks/upload-picture", request, authenticated: true, cancellationToken);

        public Task UploadPictureAsync(UploadReservation reservation, Stream content, CancellationToken cancellationToken = default) =>
            PutStorageObjectAsync(reservation.UploadUrl, reservation.ContentType, content, cancellationToken);

        public async Task<Playlist> CreatePlaylistAsync(PlaylistWriteRequest request, CancellationToken cancellationToken = default) =>
            await PostAsync<Playlist>("playlists", request, authenticated: true, cancellationToken);

        public async Task<Playlist> UpdatePlaylistAsync(Guid playlistId, PlaylistUpdateRequest request, CancellationToken cancellationToken = default) =>
            await PutAsync<Playlist>($"playlists/{playlistId:D}", request, authenticated: true, cancellationToken);

        public async Task DeletePlaylistAsync(Guid playlistId, CancellationToken cancellationToken = default) =>
            await DeleteAsync($"playlists/{playlistId:D}", authenticated: true, cancellationToken);

        public async Task AddTrackToPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken = default)
        {
            using var response = await SendJsonAsync(HttpMethod.Post, $"playlists/{playlistId:D}/tracks", new AddPlaylistTrackRequest(trackId), authenticated: true, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        public async Task<int> AddAlbumToPlaylistAsync(Guid playlistId, Guid albumId, CancellationToken cancellationToken = default)
        {
            using var request = await CreateRequestAsync(HttpMethod.Post,
                $"playlists/{playlistId:D}/albums/{albumId:D}", authenticated: true, cancellationToken);
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync(TypeInfo<AlbumPlaylistAddResult>(), cancellationToken)
                ?? throw new InvalidDataException("The Musify API returned an empty album playlist result.");
            if (result.AddedCount < 0)
                throw new InvalidDataException("The Musify API returned an invalid album playlist result.");
            return result.AddedCount;
        }

        public async Task<UploadReservation> ReserveAlbumPictureAsync(PictureUploadRequest request, CancellationToken cancellationToken = default) =>
            await PostAsync<UploadReservation>("albums/upload-picture", request, authenticated: true, cancellationToken);

        public async Task<Album> CreateAlbumAsync(AlbumWriteRequest request, CancellationToken cancellationToken = default) =>
            await PostAsync<Album>("albums", request, authenticated: true, cancellationToken);

        public async Task<Album> UpdateAlbumAsync(Guid albumId, AlbumUpdateRequest request, CancellationToken cancellationToken = default) =>
            await PutAsync<Album>($"albums/{albumId:D}", request, authenticated: true, cancellationToken);

        public Task DeleteAlbumAsync(Guid albumId, CancellationToken cancellationToken = default) =>
            DeleteAsync($"albums/{albumId:D}", authenticated: true, cancellationToken);

        public Task AddTrackToAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken = default) =>
            SendNoContentAsync(HttpMethod.Post, $"albums/{albumId:D}/tracks/{trackId:D}", authenticated: true, cancellationToken);

        public Task RemoveTrackFromAlbumAsync(Guid albumId, Guid trackId, CancellationToken cancellationToken = default) =>
            DeleteAsync($"albums/{albumId:D}/tracks/{trackId:D}", authenticated: true, cancellationToken);

        public Task RemoveTrackFromPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken = default) =>
            DeleteAsync($"playlists/{playlistId:D}/tracks/{trackId:D}", authenticated: true, cancellationToken);

        public async Task<Track> UpdateTrackAsync(Guid trackId, TrackUpdateRequest request, CancellationToken cancellationToken = default) =>
            await PutAsync<Track>($"tracks/{trackId:D}", request, authenticated: true, cancellationToken);

        public Task DeleteTrackAsync(Guid trackId, CancellationToken cancellationToken = default) =>
            DeleteAsync($"tracks/{trackId:D}", authenticated: true, cancellationToken);

        public async Task<Track> UploadTrackAsync(TrackUploadRequest request, CancellationToken cancellationToken = default)
        {
            var reservation = await PostAsync<TrackUploadUrls>("tracks/upload-urls", new TrackUploadUrlsRequest(
                request.PictureFileType, request.PictureContentType, request.AudioFileType, request.AudioContentType,
                request.PictureSizeBytes, request.AudioSizeBytes), authenticated: true, cancellationToken);

            await PutStorageObjectAsync(reservation.PictureUploadUrl, request.PictureContentType, request.PictureContent, cancellationToken);
            await PutStorageObjectAsync(reservation.AudioUploadUrl, request.AudioContentType, request.AudioContent, cancellationToken);

            return await PostAsync<Track>("tracks", new CreateTrackRequest(
                request.Title, reservation.PictureIntentId, reservation.AudioIntentId, request.Tags, request.IsExplicit), authenticated: true, cancellationToken);
        }

        private async Task<T> GetAsync<T>(string path, bool authenticated, CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(HttpMethod.Get, path, authenticated, cancellationToken);
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
            return await response.Content.ReadFromJsonAsync(TypeInfo<T>(), cancellationToken)
                ?? throw new InvalidDataException("The Musify API returned an empty response body.");
        }

        private async Task<T> PostAsync<T>(string path, object body, bool authenticated, CancellationToken cancellationToken)
        {
            using var response = await SendJsonAsync(HttpMethod.Post, path, body, authenticated, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
            return await response.Content.ReadFromJsonAsync(TypeInfo<T>(), cancellationToken)
                ?? throw new InvalidDataException("The Musify API returned an empty response body.");
        }

        private async Task<T> PutAsync<T>(string path, object body, bool authenticated, CancellationToken cancellationToken)
        {
            using var response = await SendJsonAsync(HttpMethod.Put, path, body, authenticated, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
            return await response.Content.ReadFromJsonAsync(TypeInfo<T>(), cancellationToken)
                ?? throw new InvalidDataException("The Musify API returned an empty response body.");
        }

        private async Task<HttpResponseMessage> SendJsonAsync(HttpMethod method, string path, object body, bool authenticated, CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(method, path, authenticated, cancellationToken);
            var jsonTypeInfo = MusifyJsonContext.Default.GetTypeInfo(body.GetType())
                ?? throw new InvalidOperationException($"No source-generated JSON contract exists for {body.GetType().Name}.");
            request.Content = JsonContent.Create(body, jsonTypeInfo);
            return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }

        private async Task<HttpRequestMessage> CreateRequestAsync(HttpMethod method, string path, bool authenticated, CancellationToken cancellationToken)
        {
            var request = new HttpRequestMessage(method, path);
            if (_tokenProvider != null)
            {
                var accessToken = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
                if (!string.IsNullOrWhiteSpace(accessToken))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                }
            }

            if (authenticated && request.Headers.Authorization == null)
            {
                request.Dispose();
                throw new InvalidOperationException("This operation requires an authenticated Musify session.");
            }

            return request;
        }

        private async Task DeleteAsync(string path, bool authenticated, CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(HttpMethod.Delete, path, authenticated, cancellationToken);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        private async Task SendNoContentAsync(HttpMethod method, string path, bool authenticated, CancellationToken cancellationToken)
        {
            using var request = await CreateRequestAsync(method, path, authenticated, cancellationToken);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        private static async Task PutStorageObjectAsync(string uploadUrl, string contentType, Stream content, CancellationToken cancellationToken)
        {
            if (!Uri.TryCreate(uploadUrl, UriKind.Absolute, out var storageUri) ||
                (storageUri.Scheme != Uri.UriSchemeHttp && storageUri.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(storageUri.UserInfo) ||
                !string.IsNullOrEmpty(storageUri.Fragment))
            {
                throw new InvalidDataException("The Musify API returned an invalid upload URL.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Put, uploadUrl);
            request.Content = new StreamContent(content);
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
            using var response = await StorageHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            throw new MusifyApiException(response.StatusCode, $"Musify request failed with HTTP {(int)response.StatusCode}.");
        }

        private static string BuildQuery(params (string Key, string? Value)[] values) =>
            string.Join("&", values.Where(value => value.Value != null)
                .Select(value => $"{Uri.EscapeDataString(value.Key)}={Uri.EscapeDataString(value.Value!)}"));

        private static JsonTypeInfo<T> TypeInfo<T>() => (JsonTypeInfo<T>)MusifyJsonContext.Default.GetTypeInfo(typeof(T))!;
    }
}
