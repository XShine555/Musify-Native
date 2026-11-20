using Musify.Native.Core.Api.Contracts;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Shared;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Api
{
    public interface IPlaylistsApi
    {
        Uri GetPlaylistCoverUri(Guid playlistId, CoverSize size);

        Task<Page<Playlist>> GetUserPlaylistsAsync(
            string userId,
            bool onlyPublic,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<Playlist> GetPlaylistAsync(Guid playlistId, CancellationToken cancellationToken);

        Task<Page<Track>> GetPlaylistTracksAsync(
            Guid playlistId,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken
        );

        Task<Playlist> CreatePlaylistAsync(
            PlaylistWriteRequest request,
            CancellationToken cancellationToken
        );

        Task<Playlist> ChangePlaylistAsync(
            Guid playlistId,
            ChangePlaylistRequest request,
            CancellationToken cancellationToken
        );

        Task<Playlist> ChangePlaylistImageAsync(
            Guid playlistId,
            ChangePlaylistImageRequest request,
            CancellationToken cancellationToken
        );

        Task DeletePlaylistAsync(Guid playlistId, CancellationToken cancellationToken);

        Task AddTrackToPlaylistAsync(Guid playlistId, Guid trackId, CancellationToken cancellationToken);

        Task<int> AddAlbumToPlaylistAsync(
            Guid playlistId,
            Guid albumId,
            CancellationToken cancellationToken
        );

        Task RemoveTrackFromPlaylistAsync(
            Guid playlistId,
            Guid trackId,
            CancellationToken cancellationToken
        );
    }
}
