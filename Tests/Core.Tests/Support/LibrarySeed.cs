using Musify.Native.Core.Models.Albums;
using Musify.Native.Core.Models.Playlists;
using Musify.Native.Core.Models.Tracks;

namespace Musify.Native.Core.Tests.Support
{
    public static class LibrarySeed
    {
        public static Track Track(int id, string title, TrackAudioStatus status, params string[] tags) =>
            TestData.Track(id, title: title, owner: "owner") with { AudioStatus = status, Tags = tags };

        public static Playlist Playlist(int id, string name, string? description) =>
            TestData.Playlist(id, name) with { Description = description };

        public static Album Album(int id, string title) => TestData.Album(id, owner: "owner") with { Title = title };
    }
}
