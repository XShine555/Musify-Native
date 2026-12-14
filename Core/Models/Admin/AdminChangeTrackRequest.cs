namespace Musify.Native.Core.Models.Admin
{
    public sealed record AdminChangeTrackRequest(string OwnerUserId, string Title, IReadOnlyList<string> Tags, string Reason);
}
