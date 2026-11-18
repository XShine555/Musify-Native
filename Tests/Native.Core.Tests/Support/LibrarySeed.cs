using Native.Core.Models.Albums;
using Native.Core.Models.Playlists;
using Native.Core.Models.Tracks;

namespace Native.Core.Tests.Support
{
    /// <summary>Builds library rows with a chosen processing status and genres, for filter and state tests.</summary>
    public static class LibrarySeed
    {
        public static Track Track(int id, string title, string status, params string[] tags) =>
            TestData.Track(id, title: title, owner: "owner") with { AudioStatus = status, Tags = tags };

        public static Playlist Playlist(int id, string name, string? description) =>
            TestData.Playlist(id, name) with { Description = description };

        public static Album Album(int id, string title) => TestData.Album(id, owner: "owner") with { Title = title };
    }
}
