namespace Musify.Native.Core.Models.CoAuthors
{
    public sealed record CoAuthorMember(
        string UserId,
        string Name,
        CoAuthorStatus Status,
        string InvitedByUserId,
        DateTime InvitedAt,
        DateTime? AcceptedAt);
}
