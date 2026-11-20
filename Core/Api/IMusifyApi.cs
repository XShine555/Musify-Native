namespace Musify.Native.Core.Api
{
    public interface IMusifyApi
    {
        ITracksApi Tracks { get; }

        IPlaylistsApi Playlists { get; }

        IAlbumsApi Albums { get; }

        IUsersApi Users { get; }

        IListeningApi Listening { get; }

        IUploadsApi Uploads { get; }
    }
}
