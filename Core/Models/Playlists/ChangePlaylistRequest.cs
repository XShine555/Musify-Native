namespace Musify.Native.Core.Models.Playlists
{
    /// <summary>Full playlist metadata for <c>PUT playlists/{id}</c>. A null or empty description clears it.</summary>
    public sealed record ChangePlaylistRequest(string Name, string? Description, string Visibility);
}
