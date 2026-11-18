using Native.Core.Models.Tracks;

namespace Native.Core.State.Library
{
    internal sealed class FavoriteTrackOverrides
    {
        private readonly Dictionary<Guid, FavoriteTrackOverride> _overrides = [];

        private long _version;

        public void Apply(Track track, bool isLiked)
        {
            var version = checked(++_version);
            _overrides[track.Id] = new FavoriteTrackOverride(version, LibrarySnapshot.CloneTrack(track), isLiked);
        }

        public IReadOnlyList<Track> Merge(IEnumerable<Track> serverFavorites)
        {
            var merged = serverFavorites.ToList();
            foreach (var change in _overrides.Values.OrderBy(change => change.Version).ToArray())
            {
                var exists = merged.Any(track => track.Id == change.Track.Id);
                if (exists == change.IsLiked)
                {
                    _overrides.Remove(change.Track.Id);
                }
                else if (change.IsLiked)
                {
                    merged.Add(change.Track);
                }
                else
                {
                    merged.RemoveAll(track => track.Id == change.Track.Id);
                }
            }

            return merged;
        }

        public void Clear() => _overrides.Clear();

        private sealed record FavoriteTrackOverride(long Version, Track Track, bool IsLiked);
    }
}
