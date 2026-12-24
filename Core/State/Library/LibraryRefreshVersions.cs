namespace Musify.Native.Core.State.Library
{
    sealed class LibraryRefreshVersions
    {
        long _ownedTracks;

        long _favorites;

        long _playlists;

        long _albums;

        public LibraryRefreshRequest BeginFull() =>
            new LibraryRefreshRequest(++_ownedTracks, ++_favorites, ++_playlists, ++_albums);

        public LibraryRefreshRequest BeginPlaylists() => new LibraryRefreshRequest(-1, -1, ++_playlists, -1);

        public LibraryRefreshRequest BeginOwnedTracks() => new LibraryRefreshRequest(++_ownedTracks, -1, -1, -1);

        public void InvalidateOwnedTracks() => _ownedTracks++;

        public void InvalidateTracks()
        {
            _ownedTracks++;
            _favorites++;
        }

        public void InvalidatePlaylists() => _playlists++;

        public void InvalidateAll()
        {
            _ownedTracks++;
            _favorites++;
            _playlists++;
            _albums++;
        }

        public bool IsCurrent(long request, LibraryRefreshSection section)
        {
            var current = section switch
            {
                LibraryRefreshSection.OwnedTracks => _ownedTracks,
                LibraryRefreshSection.Favorites => _favorites,
                LibraryRefreshSection.Playlists => _playlists,
                LibraryRefreshSection.Albums => _albums,
                _ => throw new ArgumentOutOfRangeException(nameof(section))
            };

            return request >= 0 && request == current;
        }
    }
}
