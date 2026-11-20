namespace Musify.Native.Core.Models.Playlists
{
    public sealed record ChangePlaylistRequest(string Name, string? Description, PlaylistVisibility Visibility);
}
