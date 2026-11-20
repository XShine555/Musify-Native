namespace Musify.Native.Core.Models.Playlists
{
    public sealed record PlaylistWriteRequest(
        string Name,
        string? Description,
        PlaylistVisibility Visibility,
        Guid? PictureIntentId);
}
