namespace Musify.Native.Core.Features.Albums
{
    /// <summary>A playlist that an album can be added to from its context menu.</summary>
    public sealed record AlbumPlaylistTarget(Guid Id, string Name);
}
