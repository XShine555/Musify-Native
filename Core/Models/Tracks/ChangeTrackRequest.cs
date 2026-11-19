namespace Musify.Native.Core.Models.Tracks
{
    /// <summary>Full track metadata for <c>PUT tracks/{id}</c>.</summary>
    public sealed record ChangeTrackRequest(string Title, IReadOnlyList<string> Tags);
}
