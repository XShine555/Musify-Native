namespace Musify.Native.Core.Models.Albums
{
    /// <summary>Full album metadata for <c>PUT albums/{id}</c>. A null description or release year clears it.</summary>
    public sealed record ChangeAlbumRequest(string Title, string? Description, int? ReleaseYear);
}
