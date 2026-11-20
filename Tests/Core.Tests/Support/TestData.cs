using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Tests.Support
{
    public static class TestData
    {
        public static Track Track(int id, string owner, string? title) => new Track(
            Guid.Parse($"10000000-0000-0000-0000-{id:000000000000}"), title ?? $"Track {id}", "Artist",
            TrackAudioStatus.Completed, 120, 0, DateTime.UnixEpoch, DateTime.UnixEpoch, owner, [], IsExplicit: false);

        public static Playlist Playlist(int id, string name) => new Playlist(
            Guid.Parse($"20000000-0000-0000-0000-{id:000000000000}"), name, null, null, null, null,
            PlaylistVisibility.Private, DateTime.UnixEpoch, DateTime.UnixEpoch, []);

        public static Album Album(int id, string owner) => new Album(
            Guid.Parse($"30000000-0000-0000-0000-{id:000000000000}"), $"Album {id}", null, null,
            owner, 0, null, null, null, DateTime.UnixEpoch, DateTime.UnixEpoch, []);
    }
}
