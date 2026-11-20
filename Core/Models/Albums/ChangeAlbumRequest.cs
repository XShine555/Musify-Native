namespace Musify.Native.Core.Models.Albums
{
    public sealed record ChangeAlbumRequest(string Title, string? Description, int? ReleaseYear);
}
