using Microsoft.Extensions.Logging;
using Musify.Native.Core.Api.Endpoints;
using Musify.Native.Core.Api.Http;
using Musify.Native.Core.Session;

namespace Musify.Native.Core.Api
{
    public sealed class MusifyApiClient : IMusifyApi
    {
        public MusifyApiClient(
            HttpClient httpClient,
            StorageHttpClient storage,
            MusifyApiOptions options,
            IAccessTokenProvider tokenProvider,
            ILoggerFactory loggerFactory)
        {
            var http = new MusifyApiHttp(
                httpClient,
                storage,
                options,
                tokenProvider,
                loggerFactory.CreateLogger<MusifyApiHttp>());

            Tracks = new TracksApi(http);
            Albums = new AlbumsApi(http);
            Playlists = new PlaylistsApi(http, Albums);
            Users = new UsersApi(http);
            Listening = new ListeningApi(http);
            Uploads = new UploadsApi(http);
            CoAuthors = new CoAuthorsApi(http);
            Notifications = new NotificationsApi(http);
            Admin = new AdminApi(http);
        }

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
