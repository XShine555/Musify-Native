namespace Musify.Native.Core.Models.Tracks
{
    /// <summary>Body of <c>PATCH tracks/{id}/image</c>: the intent returned by the picture upload.</summary>
    public sealed record ChangeTrackImageRequest(Guid ImageIntentId);
}
