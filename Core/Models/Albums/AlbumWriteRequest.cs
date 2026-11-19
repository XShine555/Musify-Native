namespace Musify.Native.Core.Models.Albums
{
    public sealed record AlbumWriteRequest(string Title, string? Description, int? ReleaseYear, Guid PictureIntentId);
}
