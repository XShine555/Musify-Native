namespace Musify.Native.Core.Models.Users
{
    public sealed record UserSummary(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        bool IsFollowedByViewer);
}
