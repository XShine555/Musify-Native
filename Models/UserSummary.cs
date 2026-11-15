namespace Native.Models
{
    public sealed record UserSummary(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        bool IsFollowedByViewer);
}
