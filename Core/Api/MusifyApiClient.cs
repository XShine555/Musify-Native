using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Endpoints;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Api
{
    public sealed class MusifyApiClient : IMusifyApi
    {
        readonly MusifyApiHttp _http;

        // MusifyApiHttp is internal, so its logger cannot appear in this public constructor: it comes from the factory.
        public MusifyApiClient(
            HttpClient httpClient,
            StorageHttpClient storage,
            MusifyApiOptions options,
            IAccessTokenProvider tokenProvider,
            ILoggerFactory loggerFactory)
        {
            _http = new MusifyApiHttp(
                httpClient,
                storage,
                options,
                tokenProvider,
                loggerFactory.CreateLogger<MusifyApiHttp>());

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
