using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;

namespace Musify.Native.Core.ViewModels
{
    public interface ICollectionViewModelFactory
    {
        CollectionViewModel CreateAlbum(Album album);

        CollectionViewModel CreatePlaylist(Playlist playlist, int? trackCount);
    }
}
