namespace Musify.Native.Core.Models.PlayBack.Contexts
{
    public sealed record SelectionPlayBackContext(IReadOnlyList<Guid> TrackIds) : PlayBackContext;
}
