namespace Native.Models
{
    public sealed record AlbumWriteRequest(string Title, string? Description, int? ReleaseYear, Guid PictureIntentId);
}
