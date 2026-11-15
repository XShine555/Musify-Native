namespace Native.Models
{
    public sealed record AlbumUpdateRequest(string? NewTitle, string? NewDescription, int? NewReleaseYear, Guid? NewPictureIntentId);
}
