using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Api
{
    /// <summary>
    /// Entry point for the Musify API. It owns the shared HTTP core and one client per resource, so the view-model and
    /// state layers can take a single client and reach the resource they need through its property.
    /// </summary>
    public sealed class MusifyApiClient
    {
        readonly MusifyApiHttp _http;

        public MusifyApiClient(HttpClient httpClient, MusifyApiOptions options, IAccessTokenProvider? tokenProvider)
        {
            _http = new MusifyApiHttp(httpClient, options, tokenProvider);

            Tracks = new TracksApi(_http);
            Playlists = new PlaylistsApi(_http);
            Albums = new AlbumsApi(_http);
            Users = new UsersApi(_http);
            Listening = new ListeningApi(_http);
            Uploads = new UploadsApi(_http);
        }

        public Uri BaseAddress => _http.BaseAddress;

        public TracksApi Tracks { get; }

        public PlaylistsApi Playlists { get; }

        public AlbumsApi Albums { get; }

        public UsersApi Users { get; }

        public ListeningApi Listening { get; }

        public UploadsApi Uploads { get; }
    }
}
