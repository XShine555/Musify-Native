namespace Musify.Native.Core.Models.Playlists
{
    public sealed record PlaylistWriteRequest(
        string Name,
        string? Description,
        string Visibility,
        Guid? PictureIntentId);
}
