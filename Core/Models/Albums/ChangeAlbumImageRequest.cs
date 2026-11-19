namespace Musify.Native.Core.Models.Albums
{
    /// <summary>Body of <c>PATCH albums/{id}/image</c>: the intent returned by the picture upload.</summary>
    public sealed record ChangeAlbumImageRequest(Guid ImageIntentId);
}
