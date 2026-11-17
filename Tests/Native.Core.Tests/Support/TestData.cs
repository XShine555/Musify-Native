using Native.Core.Models;

namespace Native.Core.Tests.Support;

public static class TestData
{
    public static Track Track(int id, string owner = "owner", string? title = null) => new(
        Guid.Parse($"10000000-0000-0000-0000-{id:000000000000}"), title ?? $"Track {id}", "Artist",
        "Completed", 120, 0, DateTime.UnixEpoch, DateTime.UnixEpoch, owner, [], false);

    public static Playlist Playlist(int id, string name = "Playlist") => new(
        Guid.Parse($"20000000-0000-0000-0000-{id:000000000000}"), name, null, null, null, null,
        "Private", DateTime.UnixEpoch, DateTime.UnixEpoch, []);

    public static Album Album(int id, string owner = "owner") => new(
        Guid.Parse($"30000000-0000-0000-0000-{id:000000000000}"), $"Album {id}", null, null,
        owner, 0, null, null, null, DateTime.UnixEpoch, DateTime.UnixEpoch, []);
}
