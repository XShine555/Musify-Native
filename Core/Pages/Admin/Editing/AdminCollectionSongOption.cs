namespace Musify.Native.Core.Pages.Admin.Editing
{
    // One entry of the "Add a song" dropdown. The first entry only reports the search status.
    public sealed record AdminCollectionSongOption(AdminCollectionSong? Song, string Label)
    {
        public bool IsEnabled => Song != null;
    }
}
