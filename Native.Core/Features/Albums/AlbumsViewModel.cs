using System.Collections.ObjectModel;
using Native.Core.Features.Library;
using Native.Core.Models;
using Native.Core.ViewModels;

namespace Native.Core.Features.Albums;

/// <summary>The albums page state: the album cards, and the playlists an album can be added to.</summary>
public sealed class AlbumsViewModel
{
    private readonly LibraryViewModel _library;

    public AlbumsViewModel(LibraryViewModel library) => _library = library;

    public ObservableCollection<CollectionViewModel> Items => _library.Albums;

    public bool HasAlbums => _library.HasAlbums;

    /// <summary>The playlists in the library, in library order. Read when the album menu opens.</summary>
    public IReadOnlyList<AlbumPlaylistTarget> PlaylistTargets() => _library.Playlists
        .Select(item => item.Playlist)
        .OfType<Playlist>()
        .Select(playlist => new AlbumPlaylistTarget(playlist.Id, playlist.Name))
        .ToArray();

    public Task AddAlbumToPlaylistAsync(Guid albumId, Guid playlistId) => _library.AddAlbumToPlaylistAsync(albumId, playlistId);
}
