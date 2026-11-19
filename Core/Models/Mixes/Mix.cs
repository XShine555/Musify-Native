namespace Musify.Native.Core.Models.Mixes
{
    public sealed record Mix(Guid Id, string Title, string? Subtitle, int ItemCount, IReadOnlyList<MixItem> Items);
}
