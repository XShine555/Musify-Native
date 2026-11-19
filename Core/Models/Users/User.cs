namespace Musify.Native.Core.Models.Users
{
    public sealed record User(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        DateTime CreatedAt,
        DateTime UpdatedAt);
}
