namespace Musify.Native.Core.Models.Tracks
{
    public sealed record ChangeTrackRequest(string Title, IReadOnlyList<string> Tags);
}
