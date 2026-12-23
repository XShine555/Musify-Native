namespace Musify.Native.Core.Models.PlayBack
{
    public sealed record PlayBackSnapshot(long Version, PlayBackState State, IReadOnlyList<PlayBackTrack> Tracks)
    {
        public string? ContextTitle { get; init; }
    }
}
