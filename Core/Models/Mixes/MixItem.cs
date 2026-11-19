namespace Musify.Native.Core.Models.Mixes
{
    public sealed record MixItem(Guid TrackId, string Title, string? Artist, double DurationSeconds, int ListensCount);
}
