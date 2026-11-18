namespace Native.Core.State.Library
{
    internal sealed class LibraryRefreshVersions
    {
        private long _ownedTracks;

        private long _favorites;

        private long _playlists;

        private long _albums;

        public LibraryRefreshRequest BeginFull() =>
            new(++_ownedTracks, ++_favorites, ++_playlists, ++_albums);

        public LibraryRefreshRequest BeginPlaylists() => new(-1, -1, ++_playlists, -1);

        public void InvalidateOwnedTracks() => _ownedTracks++;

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
