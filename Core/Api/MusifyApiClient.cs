using Microsoft.Extensions.Logging;
using Musify.Native.Core.Services.Session;

namespace Musify.Native.Core.Api
{
    public sealed class MusifyApiClient : IMusifyApi
    {
        readonly MusifyApiHttp _http;

        public MusifyApiClient(
            HttpClient httpClient,
            MusifyApiOptions options,
            IAccessTokenProvider? tokenProvider,
            ILogger<MusifyApiClient> logger)
        {
            _http = new MusifyApiHttp(httpClient, options, tokenProvider, logger);

            Tracks = new TracksApi(_http);
            Albums = new AlbumsApi(_http);
            Playlists = new PlaylistsApi(_http, Albums);
            Users = new UsersApi(_http);
            Listening = new ListeningApi(_http);
            Uploads = new UploadsApi(_http);
            CoAuthors = new CoAuthorsApi(_http);
            Notifications = new NotificationsApi(_http);
            Admin = new AdminApi(_http);
        }

        public Uri BaseAddress => _http.BaseAddress;

        public ITracksApi Tracks { get; }

        public IPlaylistsApi Playlists { get; }

        public IAlbumsApi Albums { get; }

        public IUsersApi Users { get; }

        public IListeningApi Listening { get; }

        public IUploadsApi Uploads { get; }

        public ICoAuthorsApi CoAuthors { get; }

        public INotificationsApi Notifications { get; }

        public IAdminApi Admin { get; }
    }
}
