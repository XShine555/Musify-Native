namespace Native.Models
{
    public sealed record MixItem(Guid TrackId, string Title, string? Artist, double DurationSeconds, int ListensCount);
}
