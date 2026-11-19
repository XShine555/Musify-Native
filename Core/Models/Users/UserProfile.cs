namespace Musify.Native.Core.Models.Users
{
    public sealed record UserProfile(
        string Id,
        string Name,
        string? FirstName,
        string? SecondName,
        string? ProfilePictureUrl,
        DateTime CreatedAt,
        int FollowersCount,
        int FollowingCount,
        bool IsFollowing,
        bool CanViewFollowers);
}
