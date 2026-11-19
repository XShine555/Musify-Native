namespace Musify.Native.Core.Models.Tracks
{
    public sealed record Track(
        Guid Id,
        string Title,
        string? Artist,
        string AudioStatus,
        double Duration,
        int ListensCount,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        string OwnerUserId,
        IReadOnlyList<string> Tags,
        bool IsExplicit);
}
