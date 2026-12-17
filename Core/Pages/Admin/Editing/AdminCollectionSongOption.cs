namespace Musify.Native.Core.Pages.Admin.Editing
{
    public sealed record AdminCollectionSongOption(AdminCollectionSong? Song, string Label)
    {
        public bool IsEnabled => Song != null;
    }
}
