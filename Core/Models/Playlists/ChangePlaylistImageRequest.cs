namespace Musify.Native.Core.Models.Playlists
{
    /// <summary>Body of <c>PATCH playlists/{id}/image</c>: the intent returned by the picture upload.</summary>
    public sealed record ChangePlaylistImageRequest(Guid ImageIntentId);
}
