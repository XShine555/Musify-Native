namespace Musify.Native.Core.Pages.Library
{
    public interface IArtistNames
    {
        // The artist shown on an album owned by this user, or null when no name is known for the owner.
        string? ArtistNameFor(string ownerId);
    }
}
