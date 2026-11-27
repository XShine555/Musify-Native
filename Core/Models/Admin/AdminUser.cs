namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminUser(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        UserRole Role,
        DateTime CreatedAt,
        DateTime UpdatedAt);
}
