namespace Native.Models
{
    public sealed record Mix(Guid Id, string Title, string? Subtitle, int ItemCount, IReadOnlyList<MixItem> Items);
}
