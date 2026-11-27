namespace Musify.Native.Core.Models.Admin
{
    // Whether listeners can play a track: its audio is processed and it is not being removed.
    public enum AdminTrackPublicationStatus
    {
        Unknown = 0,

        Published = 1,

        Draft = 2
    }
}
