namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminActivity(
        Guid Id,
        string ActorUserId,
        string ActorName,
        AdminResourceKind ResourceKind,
        Guid ResourceId,
        string ResourceName,
        AdminChange Change,
        string Reason,
        DateTime OccurredAt);
}
